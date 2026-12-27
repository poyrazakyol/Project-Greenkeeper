using System;
using System.Globalization;
using Greenkeeper.Core;
using Greenkeeper.Core.Events;
using UnityEngine.UIElements;

namespace Greenkeeper.UI
{
    /// <summary>
    /// Binds the shared SettingsPanel.uxml subtree (M.8b) — used by the main
    /// menu and the pause menu. Slider moves publish OnSettingsChanged at
    /// once (live FOV / sensitivity / volume); the values are written to
    /// PlayerPrefs when the panel closes.
    /// </summary>
    public sealed class SettingsPanelController
    {
        private static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");

        private readonly VisualElement _root;
        private readonly SettingsDefinitionSO _definition;
        private readonly SettingsEventChannelSO _channel;
        private readonly Slider _fov;
        private readonly Slider _sensitivity;
        private readonly Slider _volume;
        private readonly Label _fovValue;
        private readonly Label _sensitivityValue;
        private readonly Label _volumeValue;
        private readonly PanelKeyRouter _keys;
        private readonly PanelEntry _panel;
        private GameSettings _current;
        private bool _syncing;

        public bool IsOpen { get; private set; }
        public event Action Closed;

        public SettingsPanelController(VisualElement root, SettingsDefinitionSO definition, SettingsEventChannelSO channel,
            PanelKeyRouter keys = null)
        {
            _keys = keys;
            _root = root;
            _definition = definition;
            _channel = channel;
            _fov = root.Q<Slider>("fov");
            _sensitivity = root.Q<Slider>("sensitivity");
            _volume = root.Q<Slider>("volume");
            _fovValue = root.Q<Label>("fov-value");
            _sensitivityValue = root.Q<Label>("sensitivity-value");
            _volumeValue = root.Q<Label>("volume-value");

            SettingsLimits l = definition.ToLimits();
            _fov.lowValue = l.FovMin;
            _fov.highValue = l.FovMax;
            _sensitivity.lowValue = l.SensitivityMin;
            _sensitivity.highValue = l.SensitivityMax;
            _volume.lowValue = l.VolumeMin;
            _volume.highValue = l.VolumeMax;

            _fov.RegisterValueChangedCallback(_ => OnSliderChanged());
            _sensitivity.RegisterValueChangedCallback(_ => OnSliderChanged());
            _volume.RegisterValueChangedCallback(_ => OnSliderChanged());
            root.Q<Button>("settings-defaults").clicked += ResetToDefaults;
            Button back = root.Q<Button>("settings-back");
            back.clicked += Close;
            _panel = new PanelEntry("settings")
            {
                Root = root,
                DefaultFocus = () => back,
                Primary = Close,
                Cancel = Close,
            };
            Hide();
        }

        public void Open()
        {
            _current = SettingsStore.Load(_definition.ToLimits());
            Show(_current);
            IsOpen = true;
            _root.style.display = DisplayStyle.Flex;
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
            _current = SettingsStore.Save(_current, _definition.ToLimits());
            Publish();
            Hide();
            Closed?.Invoke();
        }

        private void Hide()
        {
            IsOpen = false;
            _root.style.display = DisplayStyle.None;
            if (_keys != null)
            {
                _keys.Close(_panel);
            }
        }

        private void ResetToDefaults()
        {
            _current = _definition.ToLimits().Defaults;
            Show(_current);
            Publish();
        }

        private void Show(GameSettings s)
        {
            _syncing = true;
            _fov.SetValueWithoutNotify(s.FieldOfViewDeg);
            _sensitivity.SetValueWithoutNotify(s.MouseSensitivity);
            _volume.SetValueWithoutNotify(s.MasterVolume);
            _syncing = false;
            UpdateLabels(s);
        }

        private void OnSliderChanged()
        {
            if (_syncing)
            {
                return;
            }
            _current = _definition.ToLimits().Clamp(new GameSettings
            {
                // FOV and volume in whole steps, sensitivity in tenths.
                FieldOfViewDeg = (float)Math.Round(_fov.value),
                MouseSensitivity = (float)Math.Round(_sensitivity.value, 1),
                MasterVolume = (float)Math.Round(_volume.value)
            });
            UpdateLabels(_current);
            Publish();
        }

        private void UpdateLabels(GameSettings s)
        {
            _fovValue.text = FormatFov(s.FieldOfViewDeg);
            _sensitivityValue.text = FormatSensitivity(s.MouseSensitivity);
            _volumeValue.text = FormatVolume(s.MasterVolume);
        }

        private void Publish()
        {
            if (_channel != null)
            {
                _channel.Raise(_current);
            }
        }

        public static string FormatFov(float deg) => Math.Round(deg).ToString("0", Tr) + "°";
        public static string FormatSensitivity(float m) => m.ToString("0.0", Tr) + "×";
        public static string FormatVolume(float v) => Math.Round(v).ToString("0", Tr);
    }
}
