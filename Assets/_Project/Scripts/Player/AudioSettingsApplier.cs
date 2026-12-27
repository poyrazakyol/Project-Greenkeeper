using Greenkeeper.Core;
using Greenkeeper.Core.Events;
using UnityEngine;
using UnityEngine.Audio;

namespace Greenkeeper.Gameplay
{
    /// <summary>
    /// Sends the volume settings to the mixer (M.10c) and mutes the game while
    /// its window is in the background, if asked to. The mute uses the
    /// listener's volume, so it never meets the pause menu's listener pause.
    /// Music and ambience have groups but no sounds yet (M.10e).
    /// </summary>
    public sealed class AudioSettingsApplier : MonoBehaviour
    {
        public const string Master = "MasterVolume";
        public const string Music = "MusicVolume";
        public const string Effects = "EffectsVolume";
        public const string Ambience = "AmbienceVolume";
        public const string Interface = "InterfaceVolume";

        private const float SilentDb = -80f;

        [SerializeField] private AudioMixer _mixer;
        [SerializeField] private SettingsEventChannelSO _settingsChannel;

        private bool _muteInBackground;
        private bool _focused = true;

        /// <summary>Bar 0–100 → mixer dB. The bar is the loudness factor, as it was on the listener.</summary>
        public static float ToDecibels(float volume) =>
            volume <= 0f ? SilentDb : Mathf.Max(SilentDb, 20f * Mathf.Log10(volume / 100f));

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
            AudioListener.volume = 1f;
        }

        private void Apply(GameSettings s)
        {
            if (_mixer != null)
            {
                _mixer.SetFloat(Master, ToDecibels(s.MasterVolume));
                _mixer.SetFloat(Music, ToDecibels(s.MusicVolume));
                _mixer.SetFloat(Effects, ToDecibels(s.EffectsVolume));
                _mixer.SetFloat(Ambience, ToDecibels(s.AmbienceVolume));
                _mixer.SetFloat(Interface, ToDecibels(s.InterfaceVolume));
            }
            _muteInBackground = s.MuteInBackground;
            RefreshMute();
        }

        private void OnApplicationFocus(bool focused)
        {
            _focused = focused;
            RefreshMute();
        }

        private void RefreshMute() => AudioListener.volume = _muteInBackground && !_focused ? 0f : 1f;
    }
}
