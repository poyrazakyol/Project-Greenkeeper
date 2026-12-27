using System;
using System.Collections.Generic;
using Greenkeeper.Core;
using Greenkeeper.Core.Events;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Greenkeeper.UI
{
    /// <summary>
    /// Settings screen (M.8b, five tabs since M.10c): the same
    /// SettingsPanel.uxml in the main menu and the pause menu, filled from
    /// <see cref="SettingsCatalog"/>. A change is published on
    /// OnSettingsChanged at once and written to settings.json shortly after.
    /// Resolution and window mode are applied, then asked about: without
    /// "KORU" within the countdown the old ones come back, and only a kept
    /// choice reaches the file. Keys: up/down line, left/right value, Tab
    /// between areas, PgUp/PgDn tabs, Esc back.
    /// </summary>
    public sealed class SettingsPanelController
    {
        public const int ConfirmSeconds = 15;
        /// <summary>Stepping through a list of sizes applies the one the player stops at.</summary>
        private const long WindowDelayMs = 700;
        private const long SaveDelayMs = 500;
        private const long MonitorCheckMs = 1000;

        private static readonly string[] CostWords = { "YOK", "AZ", "ORTA", "ÇOK" };

        private readonly VisualElement _root;
        private readonly SettingsEventChannelSO _channel;
        private readonly PanelKeyRouter _keys;
        private readonly PanelEntry _panel;
        private readonly SettingsContext _context;
        private readonly List<SettingsTab> _tabs;
        private readonly List<Button> _tabButtons = new List<Button>();
        private readonly List<SettingRowElement> _rows = new List<SettingRowElement>();
        private readonly ScrollView _list;
        private readonly Label _title;
        private readonly Label _infoTitle;
        private readonly Label _infoText;
        private readonly VisualElement _cost;
        private readonly Label _costWord;
        private readonly List<VisualElement> _costPips;
        private readonly Button _defaults;
        private readonly Button _back;
        private readonly ConfirmDialogController _confirm;
        private readonly IVisualElementScheduledItem _save;
        private readonly IVisualElementScheduledItem _applyWindow;
        private readonly IVisualElementScheduledItem _watchMonitor;
        private int _tab;
        private int _row;
        /// <summary>What the player has; the file follows it.</summary>
        private GameSettings _current;
        /// <summary>Shown size / mode that is not applied or not kept yet.</summary>
        private GameSettings? _trial;
        private long _monitor;

        public bool IsOpen { get; private set; }
        public event Action Closed;

        public SettingsPanelController(VisualElement root, SettingsDefinitionSO definition, SettingsEventChannelSO channel,
            InputActionAsset actions, PanelKeyRouter keys = null)
        {
            _root = root;
            _channel = channel;
            _keys = keys;
            _context = new SettingsContext(definition);
            _tabs = SettingsCatalog.Build(actions);
            _list = root.Q<ScrollView>("settings-list");
            _title = root.Q<Label>("settings-tab-title");
            _infoTitle = root.Q<Label>("settings-info-title");
            _infoText = root.Q<Label>("settings-info-text");
            _cost = root.Q<VisualElement>("settings-cost");
            _costWord = root.Q<Label>("settings-cost-word");
            _costPips = _cost.Query<VisualElement>(className: "settings-pip").ToList();
            _defaults = root.Q<Button>("settings-defaults");
            _back = root.Q<Button>("settings-back");
            _confirm = new ConfirmDialogController(root.Q<VisualElement>("settings-confirm"), keys);

            VisualElement tabs = root.Q<VisualElement>("settings-tabs");
            for (int i = 0; i < _tabs.Count; i++)
            {
                int index = i;
                var button = new Button { name = "tab-" + _tabs[i].Id, text = _tabs[i].Label };
                button.AddToClassList("menu-bar");
                button.AddToClassList("settings-tab");
                var mark = new SlantBlock { pickingMode = PickingMode.Ignore };
                mark.AddToClassList("menu-bar__mark");
                button.Add(mark);
                button.clicked += () => ShowTab(index, focusRow: false);
                tabs.Add(button);
                _tabButtons.Add(button);
            }
            _defaults.clicked += ResetTab;
            _back.clicked += Close;
            root.RegisterCallback<NavigationMoveEvent>(OnMove, TrickleDown.TrickleDown);
            root.RegisterCallback<FocusInEvent>(OnFocusIn);
            VisualElement screen = root.Q<VisualElement>("settings-root");
            screen.RegisterCallback<GeometryChangedEvent>(evt =>
                screen.EnableInClassList("settings-screen--narrow", evt.newRect.width < ScreenFit.NarrowBelow));

            _save = root.schedule.Execute(Save);
            _save.Pause();
            _applyWindow = root.schedule.Execute(ApplyTrial);
            _applyWindow.Pause();
            _watchMonitor = root.schedule.Execute(CheckMonitor).Every(MonitorCheckMs);
            _watchMonitor.Pause();

            _panel = new PanelEntry("settings")
            {
                Root = root,
                DefaultFocus = () => _rows.Count > 0 ? (VisualElement)_rows[_row] : _back,
                Primary = Activate,
                Cancel = Close,
                Page = direction => ShowTab((_tab + direction + _tabs.Count) % _tabs.Count, focusRow: true),
                TabStops = Areas
            };
            Hide();
        }

        public void Open()
        {
            _current = SettingsStore.Load(_context.Limits);
            _context.OwnMix = _current.Preset == GraphicsPreset.Custom ? _current.Graphics : (GraphicsValues?)null;
            _trial = null;
            ReadMonitor();
            IsOpen = true;
            _root.style.display = DisplayStyle.Flex;
            _watchMonitor.Resume();
            ShowTab(0, focusRow: false);
            if (_keys != null)
            {
                _keys.Open(_panel);
            }
        }

        public void Close()
        {
            if (!IsOpen)
            {
                return;
            }
            if (_trial.HasValue && !_confirm.IsOpen)
            {
                ApplyTrial(); // picked a moment ago: ask first, then the player may leave
                return;
            }
            if (_confirm.IsOpen)
            {
                _confirm.Cancel();
            }
            Save();
            Hide();
            Closed?.Invoke();
        }

        private void Hide()
        {
            IsOpen = false;
            _root.style.display = DisplayStyle.None;
            _watchMonitor.Pause();
            if (_keys != null)
            {
                _keys.Close(_panel);
            }
        }

        // ---------------------------------------------------------------- lists

        private void ShowTab(int index, bool focusRow)
        {
            _tab = index;
            _row = 0;
            SettingsTab tab = _tabs[index];
            for (int i = 0; i < _tabButtons.Count; i++)
            {
                _tabButtons[i].EnableInClassList("settings-tab--open", i == index);
            }
            _title.text = tab.Label;
            _defaults.style.display = tab.Reset != null ? DisplayStyle.Flex : DisplayStyle.None;
            _list.Clear();
            _rows.Clear();
            foreach (SettingRow row in tab.Rows)
            {
                var element = new SettingRowElement(row);
                element.Picked += (e, step) => Change(e.Row, step);
                _rows.Add(element);
                _list.Add(element);
            }
            _list.scrollOffset = Vector2.zero;
            RefreshRows();
            Explain(null);
            if (focusRow)
            {
                _rows[0].Focus();
            }
        }

        private GameSettings Shown => _trial ?? _current;

        private void RefreshRows()
        {
            foreach (SettingRowElement row in _rows)
            {
                row.Refresh(_context, Shown);
            }
        }

        private void OnFocusIn(FocusInEvent evt)
        {
            if (evt.target is SettingRowElement row)
            {
                _row = _rows.IndexOf(row);
                Explain(row.Row);
            }
            else if (evt.target is Button)
            {
                Explain(null);
            }
        }

        /// <summary>Right-hand text: the selected line, or the tab when no line is selected.</summary>
        private void Explain(SettingRow row)
        {
            _infoTitle.text = row != null ? row.Label : _tabs[_tab].Label;
            _infoText.text = row != null ? row.Description : _tabs[_tab].Summary;
            bool hasCost = row != null && row.Kind != SettingKind.Key;
            _cost.style.visibility = hasCost ? Visibility.Visible : Visibility.Hidden;
            if (hasCost)
            {
                _costWord.text = CostWords[(int)row.Cost];
                for (int i = 0; i < _costPips.Count; i++)
                {
                    _costPips[i].EnableInClassList("settings-pip--on", i < (int)row.Cost);
                }
            }
        }

        // ------------------------------------------------------------- changing

        private void Change(SettingRow row, int step)
        {
            GameSettings next = _context.Limits.Clamp(row.With(_context, Shown, step));
            if (row.NeedsConfirmation)
            {
                Try(next);
                return;
            }
            // The unconfirmed window stays apart from everything else.
            _current = _trial.HasValue ? WithWindow(next, _current) : next;
            if (_trial.HasValue)
            {
                _trial = next;
            }
            Keep();
        }

        private void ResetTab()
        {
            GameSettings next = _tabs[_tab].Reset(_context, Shown);
            bool window = !SameWindow(next, _current);
            _current = WithWindow(next, _current);
            Keep();
            if (window)
            {
                Try(next);
            }
        }

        private void Keep()
        {
            RefreshRows();
            Publish(_current);
            _save.ExecuteLater(SaveDelayMs);
        }

        private void Save()
        {
            _save.Pause();
            _current = SettingsStore.Save(_current, _context.Limits);
        }

        private void Publish(GameSettings settings)
        {
            if (_channel != null)
            {
                _channel.Raise(settings);
            }
        }

        // --------------------------------------------------- "Bu ayarı koru?"

        private void Try(GameSettings next)
        {
            _trial = next;
            RefreshRows();
            _applyWindow.ExecuteLater(WindowDelayMs);
        }

        private void ApplyTrial()
        {
            _applyWindow.Pause();
            if (!_trial.HasValue || _confirm.IsOpen)
            {
                return;
            }
            if (SameWindow(_trial.Value, _current))
            {
                _trial = null; // stepped away and back
                return;
            }
            Publish(_trial.Value);
            _confirm.Show("Bu ayarı koru?", "", "Koru", KeepWindow, cancelText: "Geri al · ESC", onCancel: RevertWindow);
            _confirm.CountDown(ConfirmSeconds, left => $"{left} saniye içinde onaylamazsan eski görüntüye dönülür.");
        }

        private void KeepWindow()
        {
            _current = WithWindow(_current, _trial ?? _current);
            _trial = null;
            Save();
            ReadMonitor();
            RefreshRows();
        }

        private void RevertWindow()
        {
            _trial = null;
            Publish(_current);
            RefreshRows();
        }

        private static bool SameWindow(in GameSettings a, in GameSettings b) =>
            a.ResolutionWidth == b.ResolutionWidth && a.ResolutionHeight == b.ResolutionHeight && a.WindowMode == b.WindowMode;

        /// <summary>The settings with the window part of others.</summary>
        private static GameSettings WithWindow(GameSettings settings, in GameSettings window)
        {
            settings.ResolutionWidth = window.ResolutionWidth;
            settings.ResolutionHeight = window.ResolutionHeight;
            settings.WindowMode = window.WindowMode;
            return settings;
        }

        private void ReadMonitor()
        {
            _monitor = DisplaySettings.CurrentMonitorId;
            _context.Monitor = DisplaySettings.CurrentMonitor();
        }

        /// <summary>The window was dragged to the other monitor: its list is another one.</summary>
        private void CheckMonitor()
        {
            if (DisplaySettings.CurrentMonitorId != _monitor)
            {
                ReadMonitor();
                RefreshRows();
            }
        }

        // ----------------------------------------------------------------- keys

        /// <summary>Enter on a line: a switch flips, a picked size is applied at once.</summary>
        private void Activate()
        {
            if (!(Focused is SettingRowElement element))
            {
                return;
            }
            if (element.Row.Kind == SettingKind.Switch)
            {
                Change(element.Row, 1 - element.Row.Index(_context, Shown));
            }
            else if (element.Row.NeedsConfirmation)
            {
                ApplyTrial();
            }
        }

        private VisualElement Focused => _root.panel?.focusController.focusedElement as VisualElement;

        private List<VisualElement> Areas()
        {
            var areas = new List<VisualElement> { _tabButtons[_tab], _rows[_row], _back };
            if (_tabs[_tab].Reset != null)
            {
                areas.Insert(2, _defaults);
            }
            return areas;
        }

        private void OnMove(NavigationMoveEvent evt)
        {
            int dx = evt.direction == NavigationMoveEvent.Direction.Right ? 1 : evt.direction == NavigationMoveEvent.Direction.Left ? -1 : 0;
            int dy = evt.direction == NavigationMoveEvent.Direction.Down ? 1 : evt.direction == NavigationMoveEvent.Direction.Up ? -1 : 0;
            if ((dx == 0 && dy == 0) || _confirm.IsOpen)
            {
                return;
            }
            evt.StopPropagation();
            _root.panel.focusController.IgnoreEvent(evt);
            VisualElement focused = Focused;
            int tab = _tabButtons.IndexOf(focused as Button);
            if (tab >= 0)
            {
                if (dx > 0)
                {
                    _rows[_row].Focus();
                }
                else if (dy != 0 && tab + dy >= 0 && tab + dy < _tabs.Count)
                {
                    ShowTab(tab + dy, focusRow: false);
                    _tabButtons[_tab].Focus();
                }
            }
            else if (focused is SettingRowElement element)
            {
                MoveFromRow(element, dx, dy);
            }
            else if (dy < 0)
            {
                _rows[_rows.Count - 1].Focus();
            }
            else if (dx != 0)
            {
                bool toBack = dx > 0 || _tabs[_tab].Reset == null;
                (toBack ? _back : focused == _back ? _defaults : (VisualElement)_tabButtons[_tab]).Focus();
            }
        }

        private void MoveFromRow(SettingRowElement element, int dx, int dy)
        {
            int next = _rows.IndexOf(element) + dy;
            if (dy != 0)
            {
                if (next >= _rows.Count)
                {
                    (_tabs[_tab].Reset != null ? _defaults : _back).Focus();
                }
                else if (next >= 0)
                {
                    _rows[next].Focus();
                }
                return;
            }
            SettingRow row = element.Row;
            if (row.Kind == SettingKind.Key)
            {
                if (dx < 0)
                {
                    _tabButtons[_tab].Focus();
                }
                return;
            }
            int step = row.Index(_context, Shown) + dx;
            if (row.Enabled(Shown) && step >= 0 && step < row.Count(_context, Shown))
            {
                Change(row, step);
            }
        }
    }
}
