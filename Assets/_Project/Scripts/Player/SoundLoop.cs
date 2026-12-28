using UnityEngine;
using UnityEngine.Audio;

namespace Greenkeeper.Gameplay
{
    /// <summary>
    /// Sound slot for a loop (M.10d): plays while its level is above zero.
    /// Without a clip nothing is created and every call does nothing.
    /// </summary>
    public sealed class SoundLoop
    {
        private readonly AudioSource _source;
        private readonly float _volume;

        /// <param name="reachM">Distance at which it fades out; 0 = heard everywhere.</param>
        public SoundLoop(GameObject host, AudioClip clip, AudioMixerGroup output, float volume, float reachM = 0f)
        {
            if (clip == null)
            {
                return;
            }
            _volume = volume;
            _source = host.AddComponent<AudioSource>();
            _source.clip = clip;
            _source.loop = true;
            _source.playOnAwake = false;
            _source.outputAudioMixerGroup = output;
            _source.dopplerLevel = 0f;
            _source.spatialBlend = reachM > 0f ? 1f : 0f;
            if (reachM > 0f)
            {
                _source.rolloffMode = AudioRolloffMode.Linear;
                _source.minDistance = reachM * 0.12f;
                _source.maxDistance = reachM;
            }
        }

        public bool IsPlaying => _source != null && _source.isPlaying;

        public void Set(float level01)
        {
            if (_source == null)
            {
                return;
            }
            _source.volume = _volume * Mathf.Clamp01(level01);
            if (level01 > 0.001f && !_source.isPlaying)
            {
                _source.Play();
            }
            else if (level01 <= 0.001f && _source.isPlaying)
            {
                _source.Stop();
            }
        }
    }
}
