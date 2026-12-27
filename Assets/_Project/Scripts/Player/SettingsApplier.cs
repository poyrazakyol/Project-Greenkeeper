using Greenkeeper.Core;
using Greenkeeper.Core.Events;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.UIElements;

namespace Greenkeeper.Gameplay
{
    /// <summary>
    /// Applies the player settings in the scene it lives in (M.8b, M.10c).
    /// Reads settings.json on start and publishes it once on
    /// OnSettingsChanged, then follows the channel, so every change in the
    /// menu shows at once. Window, frame pacing and UI size work in both
    /// scenes; the rest only where it is wired (Stadium). Sound:
    /// AudioSettingsApplier.
    /// </summary>
    public sealed class SettingsApplier : MonoBehaviour
    {
        [SerializeField] private SettingsDefinitionSO _definition;
        [SerializeField] private SettingsEventChannelSO _settingsChannel;
        [Tooltip("Shared UI panel whose scale follows the UI size.")]
        [SerializeField] private PanelSettings _panelSettings;
        [Header("Stadium only")]
        [SerializeField] private CinemachineCamera _camera;
        [SerializeField] private MouseLook _look;
        [SerializeField] private LookController _visuals;
        [SerializeField] private CameraFeel _cameraFeel;
        [SerializeField] private PitchViewController _pitchView;

        private float _authoredScale = 1f;

        public GameSettings Current { get; private set; }

        private void Awake()
        {
            if (_panelSettings != null)
            {
                _authoredScale = _panelSettings.scale;
            }
        }

        private void OnEnable()
        {
            if (_settingsChannel != null)
            {
                _settingsChannel.Subscribe(Apply);
            }
        }

        private void OnDisable()
        {
            if (_settingsChannel != null)
            {
                _settingsChannel.Unsubscribe(Apply);
            }
            if (_panelSettings != null)
            {
                _panelSettings.scale = _authoredScale; // an asset: playing must not edit it
            }
        }

        private void Start()
        {
            if (_definition == null)
            {
                return;
            }
            GameSettings settings = SettingsStore.Load(_definition.ToLimits());
            if (_settingsChannel != null)
            {
                _settingsChannel.Raise(settings); // the HUD listens too
            }
            else
            {
                Apply(settings);
            }
        }

        public void Apply(GameSettings settings)
        {
            if (_definition != null)
            {
                settings = _definition.ToLimits().Clamp(settings);
            }
            Current = settings;
            DisplaySettings.ApplyWindow(settings);
            DisplaySettings.ApplyPacing(settings);
            if (_panelSettings != null)
            {
                _panelSettings.scale = _authoredScale * settings.UiScale;
            }
            if (_camera != null)
            {
                LensSettings lens = _camera.Lens;
                lens.FieldOfView = settings.FieldOfViewDeg;
                _camera.Lens = lens;
            }
            if (_look != null)
            {
                _look.SensitivityMultiplier = settings.MouseSensitivity;
                _look.InvertY = settings.InvertY;
            }
            if (_visuals != null)
            {
                _visuals.ApplyOptions(VisualOptions.From(settings, _definition != null ? _definition.brightnessRangeEv : 1f));
            }
            if (_cameraFeel != null)
            {
                _cameraFeel.Amount = settings.CameraShake / 100f;
            }
            if (_pitchView != null)
            {
                _pitchView.Toggle = settings.PitchViewToggle;
            }
        }
    }
}
