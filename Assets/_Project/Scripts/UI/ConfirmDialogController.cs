using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace Greenkeeper.UI
{
    /// <summary>
    /// Binds the shared ConfirmDialog.uxml subtree (M.8b): title, message,
    /// a primary action, an optional second action and "Vazgeç". M.10c: a
    /// countdown that cancels by itself ("Bu ayarı koru?").
    /// </summary>
    public sealed class ConfirmDialogController
    {
        private readonly VisualElement _root;
        private readonly Label _title;
        private readonly Label _message;
        private readonly Button _primary;
        private readonly Button _secondary;
        private readonly PanelKeyRouter _keys;
        private readonly PanelEntry _panel;
        private Action _onPrimary;
        private Action _onSecondary;
        private Action _onCancel;
        private readonly Button _cancel;
        private readonly IVisualElementScheduledItem _tick;
        private Func<int, string> _countdownText;
        private float _deadline;

        public bool IsOpen { get; private set; }

        /// <summary>Fired when an open dialog closes (any button or Esc).</summary>
        public event Action Hidden;

        public ConfirmDialogController(VisualElement root, PanelKeyRouter keys = null)
        {
            _root = root;
            _keys = keys;
            _title = root.Q<Label>("confirm-title");
            _message = root.Q<Label>("confirm-message");
            _primary = root.Q<Button>("confirm-primary");
            _secondary = root.Q<Button>("confirm-secondary");
            _primary.clicked += () => Run(_onPrimary);
            _secondary.clicked += () => Run(_onSecondary);
            _cancel = root.Q<Button>("confirm-cancel");
            _cancel.clicked += Cancel;
            _tick = root.schedule.Execute(Tick).Every(100);
            _tick.Pause();
            _panel = new PanelEntry("confirm")
            {
                Root = root,
                DefaultFocus = () => _primary,
                Primary = () => Run(_onPrimary),
                Cancel = Cancel,
            };
            Hide();
        }

        public void Show(string title, string message, string primaryText, Action onPrimary,
            string secondaryText = null, Action onSecondary = null, string cancelText = "Vazgeç · ESC", Action onCancel = null)
        {
            _title.text = TrText.Upper(title);
            _message.text = message;
            _primary.text = TrText.Upper(primaryText);
            _onPrimary = onPrimary;
            _onSecondary = onSecondary;
            _onCancel = onCancel;
            _cancel.text = TrText.Upper(cancelText);
            bool hasSecondary = !string.IsNullOrEmpty(secondaryText) && onSecondary != null;
            _secondary.text = TrText.Upper(secondaryText ?? "");
            _secondary.style.display = hasSecondary ? DisplayStyle.Flex : DisplayStyle.None;
            IsOpen = true;
            _root.style.display = DisplayStyle.Flex;
            if (_keys != null)
            {
                _keys.Open(_panel);
            }
        }

        /// <summary>Cancels after this many seconds of real time; the text is written once per second.</summary>
        public void CountDown(int seconds, Func<int, string> text)
        {
            _deadline = Time.realtimeSinceStartup + seconds;
            _countdownText = text;
            _tick.Resume();
            Tick();
        }

        private void Tick()
        {
            float left = _deadline - Time.realtimeSinceStartup;
            if (left <= 0f)
            {
                Cancel();
                return;
            }
            _message.text = _countdownText(Mathf.CeilToInt(left));
        }

        /// <summary>The cancel button, Esc or the end of the countdown.</summary>
        public void Cancel() => Run(_onCancel);

        public void Hide()
        {
            _tick.Pause();
            bool wasOpen = IsOpen;
            IsOpen = false;
            _root.style.display = DisplayStyle.None;
            if (_keys != null)
            {
                _keys.Close(_panel);
            }
            if (wasOpen)
            {
                Hidden?.Invoke();
            }
        }

        private void Run(Action action)
        {
            Hide();
            action?.Invoke();
        }
    }
}
