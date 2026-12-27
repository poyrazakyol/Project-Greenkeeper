using Greenkeeper.Core;
using Greenkeeper.Core.Events;
using Greenkeeper.Gameplay;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Greenkeeper.UI
{
    /// <summary>
    /// Main menu (M.8b; M.9-UI: slanted dark panel over PitchArt, ana-menu.png). "Devam Et" is enabled only once
    /// the slot has been decoded in the background (SaveSlotService) — a
    /// missing, damaged or newer-version save disables it with the reason.
    /// "Yeni Oyun" asks first when a slot file exists (its first save will
    /// overwrite it). "Ayarlar" opens the shared settings panel, "Hakkında"
    /// the credits, "Çıkış" quits. Esc closes the open sub-panel.
    /// </summary>
    public sealed class MainMenuScreen : MonoBehaviour
    {
        [SerializeField] private UIDocument _document;
        [SerializeField] private SaveSlotService _slot;
        [SerializeField] private SettingsDefinitionSO _settingsDefinition;
        [SerializeField] private SettingsEventChannelSO _settingsChannel;
        [Tooltip("M.10c: key names of the controls list.")]
        [SerializeField] private InputActionAsset _actions;
        [SerializeField] private PanelKeyRouter _keys;

        private PanelEntry _aboutPanel;
        private Button _continue;
        private Button _newGame;
        private Label _continueDetail;
        private Label _slotMessage;
        private VisualElement _lastSaveNote;
        private Label _lastSave;
        private VisualElement _about;
        private SettingsPanelController _settings;
        private ConfirmDialogController _confirm;
        private VisualElement[] _menuParts;
        private bool _bound;

        public bool AboutOpen => _about != null && _about.style.display == DisplayStyle.Flex;
        public bool SettingsOpen => _settings != null && _settings.IsOpen;
        public bool ConfirmOpen => _confirm != null && _confirm.IsOpen;

        private void OnEnable()
        {
            if (_slot != null)
            {
                _slot.StateChanged += Refresh;
            }
        }

        private void OnDisable()
        {
            if (_slot != null)
            {
                _slot.StateChanged -= Refresh;
            }
        }

        private void Start()
        {
            UnityEngine.Cursor.lockState = CursorLockMode.None;
            UnityEngine.Cursor.visible = true;
            Bind();
            Refresh();
        }

        private void Bind()
        {
            if (_bound || _document == null)
            {
                return;
            }
            VisualElement root = _document.rootVisualElement;
            _continue = root.Q<Button>("continue");
            _newGame = root.Q<Button>("new-game");
            _continueDetail = root.Q<Label>("continue-detail");
            _slotMessage = root.Q<Label>("slot-message");
            _lastSaveNote = root.Q<VisualElement>("last-save-note");
            _lastSave = root.Q<Label>("last-save");
            _about = root.Q<VisualElement>("about-root");
            _settings = new SettingsPanelController(root.Q<VisualElement>("settings-panel"), _settingsDefinition, _settingsChannel, _actions, _keys);
            _confirm = new ConfirmDialogController(root.Q<VisualElement>("confirm-dialog"), _keys);

            _continue.clicked += Continue;
            _newGame.clicked += NewGame;
            root.Q<Button>("settings").clicked += OpenSettings;
            _settings.Closed += () => ShowMenu(true);
            // 84 above, footer and its distance below.
            ScreenFit.Keep(root.Q<VisualElement>("menu-panel"), root.Q<VisualElement>("menu-root"), 84f + 90f);
            _menuParts = new[] { root.Q<VisualElement>("menu-side"), root.Q<VisualElement>("menu-panel"),
                root.Q<VisualElement>("menu-footer"), _lastSaveNote };
            root.Q<Button>("about").clicked += OpenAbout;
            Button aboutBack = root.Q<Button>("about-back");
            aboutBack.clicked += CloseAbout;
            _aboutPanel = new PanelEntry("about")
            {
                Root = _about,
                DefaultFocus = () => aboutBack,
                Primary = CloseAbout,
                Cancel = CloseAbout,
            };
            root.Q<Button>("quit").clicked += MenuQuit.Quit;
            CloseAbout();
            if (_keys != null)
            {
                // Bottom of the stack: never closes, so Esc does nothing here.
                _keys.Open(new PanelEntry("main-menu")
                {
                    Root = root.Q<VisualElement>("menu-panel"),
                    DefaultFocus = MainButton,
                    HoverSelects = true,
                });
            }
            _bound = true;
        }

        /// <summary>"Devam Et" with a readable save, else "Yeni Oyun"; none while the slot is still being read.</summary>
        private VisualElement MainButton()
        {
            if (_slot == null || _slot.State == SaveSlotService.SlotState.Reading)
            {
                return null;
            }
            return _continue.enabledSelf ? _continue : _newGame;
        }

        /// <summary>The settings have their own heading; only the pitch stays behind them.</summary>
        private void OpenSettings()
        {
            ShowMenu(false);
            _settings.Open();
        }

        private void ShowMenu(bool shown)
        {
            foreach (VisualElement part in _menuParts)
            {
                part.style.visibility = shown ? StyleKeyword.Null : new StyleEnum<Visibility>(Visibility.Hidden);
            }
        }

        private void OpenAbout()
        {
            _about.style.display = DisplayStyle.Flex;
            if (_keys != null)
            {
                _keys.Open(_aboutPanel);
            }
        }

        private void CloseAbout()
        {
            if (_about != null)
            {
                _about.style.display = DisplayStyle.None;
            }
            if (_keys != null)
            {
                _keys.Close(_aboutPanel);
            }
        }

        private void Refresh()
        {
            if (!_bound || _slot == null)
            {
                return;
            }
            bool loading = _slot.IsLoading;
            _continue.SetEnabled(_slot.CanContinue);
            _newGame.SetEnabled(!loading);
            switch (_slot.State)
            {
                case SaveSlotService.SlotState.Reading:
                    _continueDetail.text = "KAYIT OKUNUYOR…";
                    break;
                case SaveSlotService.SlotState.Empty:
                    _continueDetail.text = "KAYIT YOK";
                    break;
                case SaveSlotService.SlotState.Unavailable:
                    _continueDetail.text = "KAYIT AÇILAMIYOR";
                    break;
                default:
                    _continueDetail.text = ContinueDetail(_slot.Game);
                    break;
            }
            // M.9-UI: taped "SON KAYIT" note, only with a readable save.
            string summary = _slot.Game != null && !loading ? Summary(_slot.Game) : "";
            if (_lastSave != null)
            {
                _lastSave.text = summary;
            }
            if (_lastSaveNote != null)
            {
                _lastSaveNote.style.display = summary.Length > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            }
            _slotMessage.text = loading ? "Yükleniyor…" : _slot.Message;
        }

        /// <summary>M.9-UI "DEVAM ET" bar detail: "GÜN 4 · 3.250 ₺".</summary>
        public static string ContinueDetail(SaveGame game)
        {
            if (game == null)
            {
                return "";
            }
            return TrText.Upper($"Gün {game.Meta.day} · {Money.Format(game.Meta.balance)}");
        }

        /// <summary>"Gün 4 · 1.000 ₺ · Yeşilvadi Amatör SK"</summary>
        public static string Summary(SaveGame game)
        {
            if (game == null)
            {
                return "";
            }
            SaveMetaDto m = game.Meta;
            string club = string.IsNullOrEmpty(m.clubName) ? "" : " · " + m.clubName;
            return $"Gün {m.day} · {Money.Format(m.balance)}{club}";
        }

        private void Continue()
        {
            _slot.Continue();
            Refresh();
        }

        private void NewGame()
        {
            if (!_slot.SlotFileExists)
            {
                StartNewGame();
                return;
            }
            string which = _slot.Game != null ? $"Gün {_slot.Game.Meta.day} kaydı" : "Mevcut (açılamayan) kayıt";
            _confirm.Show("YENİ OYUN",
                $"{which}, yeni oyunun ilk kaydında (ilk gün sonu) üzerine yazılır. Devam edilsin mi?",
                "Yeni Oyun Başlat", StartNewGame);
        }

        private void StartNewGame()
        {
            _slot.NewGame();
            Refresh();
        }
    }
}
