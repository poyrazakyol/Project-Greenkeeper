using Greenkeeper.Core;
using Greenkeeper.Core.Events;
using Unity.Cinemachine;
using UnityEngine;

namespace Greenkeeper.Gameplay
{
    /// <summary>
    /// Applies the player settings (M.8b) in the scene it lives in: master
    /// volume always (AudioListener.volume, global), and — when wired, in
    /// the Stadium — the first-person camera FOV and the mouse-look
    /// sensitivity multiplier. Reads PlayerPrefs on start, then follows
    /// OnSettingsChanged so slider moves show live.
    /// </summary>
    public sealed class SettingsApplier : MonoBehaviour
    {
        [SerializeField] private SettingsDefinitionSO _definition;
        [SerializeField] private SettingsEventChannelSO _settingsChannel;
        [Tooltip("Optional (Stadium): first-person camera whose lens FOV follows the setting.")]
        [SerializeField] private CinemachineCamera _camera;
        [Tooltip("Optional (Stadium): mouse look whose sensitivity multiplier follows the setting.")]
        [SerializeField] private MouseLook _look;

        public GameSettings Current { get; private set; }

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
        }

        private void Start()
        {
            if (_definition != null)
            {
                Apply(SettingsStore.Load(_definition.ToLimits()));
            }
        }

        public void Apply(GameSettings settings)
        {
            if (_definition != null)
            {
                settings = _definition.ToLimits().Clamp(settings);
            }
            Current = settings;
            AudioListener.volume = settings.MasterVolume / 100f;
            if (_camera != null)
            {
                LensSettings lens = _camera.Lens;
                lens.FieldOfView = settings.FieldOfViewDeg;
                _camera.Lens = lens;
            }
            if (_look != null)
            {
                _look.SensitivityMultiplier = settings.MouseSensitivity;
            }
        }
    }
}
