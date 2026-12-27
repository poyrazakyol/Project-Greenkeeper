using Greenkeeper.Core;
using Greenkeeper.Core.Events;
using Greenkeeper.Gameplay;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace Greenkeeper.UI
{
    /// <summary>
    /// Pause menu (M.8b). Esc opens it over running time when no other modal
    /// screen is up (PauseMenuRules — the shop's [B] rule). While open: the
    /// Player map is suspended through OnUiModalChanged (cursor free), game
    /// time and audio pause. "Kaydet ve Ana Menü" asks for a save on
    /// OnSaveRequested and leaves for the main menu only when OnSaveCompleted
    /// reports success — a failed save keeps the player in the game with the
    /// message. "Çıkış" offers save-and-quit, quit without saving, or cancel.
    /// Esc closes the dialog / settings first, then resumes.
    /// </summary>
    public sealed class PauseMenuScreen : MonoBehaviour
    {
        [SerializeField] private UIDocument _document;
        [SerializeField] private TimeSystem _timeSystem;
        [SerializeField] private BoolEventChannelSO _uiModalChannel;
        [SerializeField] private SaveRequestEventChannelSO _saveRequestedChannel;
        [SerializeField] private SaveCompletedEventChannelSO _saveCompletedChannel;
        [SerializeField] private SettingsDefinitionSO _settingsDefinition;
        [SerializeField] private SettingsEventChannelSO _settingsChannel;
        [Tooltip("M.10c: key names of the controls list.")]
        [SerializeField] private InputActionAsset _actions;
        [SerializeField] private PanelKeyRouter _keys;

        private PanelEntry _panel;
        private VisualElement _root;
        private VisualElement _main;
        private Label _message;
        private Button[] _buttons;
        private SettingsPanelController _settings;
        private ConfirmDialogController _confirm;
        private bool _otherModalOpen;
        private bool _raisingModal;
        private bool _pausedTime;
        private bool _saving;
        private bool _quitAfterSave;

        public bool IsOpen { get; private set; }
        public bool IsSaving => _saving;
        public bool SettingsOpen => _settings != null && _settings.IsOpen;
        public bool ConfirmOpen => _confirm != null && _confirm.IsOpen;

        private void OnEnable()
        {
            if (_uiModalChannel != null)
            {
                _uiModalChannel.Subscribe(OnUiModalChanged);
            }
            if (_saveCompletedChannel != null)
            {
                _saveCompletedChannel.Subscribe(OnSaveCompleted);
            }
        }

        private void OnDisable()
        {
            if (_uiModalChannel != null)
            {
                _uiModalChannel.Unsubscribe(OnUiModalChanged);
            }
            if (_saveCompletedChannel != null)
            {
                _saveCompletedChannel.Unsubscribe(OnSaveCompleted);
            }
            // Never leave the global audio pause behind (scene change, quit).
            AudioListener.pause = false;
        }

        private void Start()
        {
            Bind();
            SetVisible(false);
        }

        private bool Bind()
        {
            if (_root != null)
            {
                return true;
            }
            if (_document == null || _document.rootVisualElement == null)
            {
                return false;
            }
            VisualElement root = _document.rootVisualElement.Q<VisualElement>("pause-root");
            if (root == null)
            {
                return false;
            }
            _root = root;
            _main = root.Q<VisualElement>("pause-main");
            _message = root.Q<Label>("pause-message");
            ScreenFit.Keep(root.Q<VisualElement>("pause-panel"), _main, 84f + 40f);
            root.Q<Label>("respawn-hint").text = KeyNames.Of(_actions, "Respawn") + " · BAŞA DÖN (OYUNDA 1 SN BASILI TUT)";
            Button resume = root.Q<Button>("resume");
            Button settings = root.Q<Button>("settings");
            Button saveMenu = root.Q<Button>("save-menu");
            Button quit = root.Q<Button>("quit");
            _buttons = new[] { resume, settings, saveMenu, quit };
            _settings = new SettingsPanelController(root.Q<VisualElement>("settings-panel"), _settingsDefinition, _settingsChannel, _actions, _keys);
            _settings.Closed += () => _main.style.display = DisplayStyle.Flex;
            _confirm = new ConfirmDialogController(root.Q<VisualElement>("confirm-dialog"), _keys);
            _confirm.Hidden += () => _main.style.display = DisplayStyle.Flex;

            resume.clicked += Resume;
            settings.clicked += OpenSettings;
            saveMenu.clicked += () => SaveAndLeave(quit: false);
            quit.clicked += AskQuit;
            _panel = new PanelEntry("pause")
            {
                Root = _main,
                DefaultFocus = () => resume,
                Primary = Resume,
                Cancel = Resume,
                HoverSelects = true,
            };
            return true;
        }

        private void OnUiModalChanged(bool open)
        {
            if (!_raisingModal && !IsOpen)
            {
                _otherModalOpen = open;
            }
        }

        /// <summary>Esc with no panel open (PanelKeyRouter).</summary>
        public void TryOpen()
        {
            bool paused = _timeSystem != null && _timeSystem.Paused;
            if (PauseMenuRules.CanOpen(IsOpen, _otherModalOpen, paused, _saving))
            {
                Open();
            }
        }

        public void Open()
        {
            if (IsOpen || !Bind())
            {
                return;
            }
            IsOpen = true;
            _message.text = "";
            SetButtonsEnabled(true);
            _main.style.display = DisplayStyle.Flex;
            if (_timeSystem != null && !_timeSystem.Paused)
            {
                _timeSystem.Paused = true;
                _pausedTime = true;
            }
            AudioListener.pause = true;
            SetVisible(true);
            if (_keys != null)
            {
                _keys.Open(_panel);
            }
            RaiseModal(true);
        }

        public void Resume()
        {
            if (!IsOpen || _saving)
            {
                return;
            }
            _settings.Close();
            _confirm.Hide();
            IsOpen = false;
            if (_keys != null)
            {
                _keys.Close(_panel);
            }
            SetVisible(false);
            if (_pausedTime && _timeSystem != null)
            {
                _timeSystem.Paused = false;
            }
            _pausedTime = false;
            AudioListener.pause = false;
            _otherModalOpen = false;
            RaiseModal(false);
        }

        private void OpenSettings()
        {
            _main.style.display = DisplayStyle.None;
            _settings.Open();
        }

        private void AskQuit()
        {
            _main.style.display = DisplayStyle.None;
            _confirm.Show("ÇIKIŞ", "Son kayıttan sonraki ilerleme kaydedilmezse kaybolur.",
                "Kaydet ve çık", () => SaveAndLeave(quit: true),
                "Kaydetmeden çık", MenuQuit.Quit);
        }

        private void SaveAndLeave(bool quit)
        {
            if (_saving || _saveRequestedChannel == null)
            {
                return;
            }
            _saving = true;
            _quitAfterSave = quit;
            SetButtonsEnabled(false);
            _message.text = "Kaydediliyor…";
            _saveRequestedChannel.Raise(SaveReason.Menu);
        }

        private void OnSaveCompleted(SaveOutcome outcome)
        {
            if (!_saving || outcome.Reason != SaveReason.Menu)
            {
                return;
            }
            _saving = false;
            if (!outcome.Success)
            {
                _message.text = "Kaydedilemedi: " + outcome.Error;
                SetButtonsEnabled(true);
                return;
            }
            AudioListener.pause = false;
            if (_quitAfterSave)
            {
                MenuQuit.Quit();
                return;
            }
            // The modal stays raised: the scene is unloading, the cursor stays free for the menu.
            SceneManager.LoadScene(GameSession.MainMenuScene);
        }

        private void SetButtonsEnabled(bool enabled)
        {
            if (_buttons == null)
            {
                return;
            }
            foreach (Button b in _buttons)
            {
                b.SetEnabled(enabled);
            }
        }

        private void RaiseModal(bool open)
        {
            if (_uiModalChannel == null)
            {
                return;
            }
            _raisingModal = true;
            _uiModalChannel.Raise(open);
            _raisingModal = false;
        }

        private void SetVisible(bool visible)
        {
            if (_root != null)
            {
                _root.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
            }
        }
    }
}
