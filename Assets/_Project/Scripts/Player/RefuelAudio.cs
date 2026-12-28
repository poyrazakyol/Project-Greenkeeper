using UnityEngine;
using UnityEngine.Audio;

namespace Greenkeeper.Gameplay
{
    /// <summary>SFX_Refuel while the tank is being filled at the shed (M.10d). No clip = silent.</summary>
    [RequireComponent(typeof(ToolController))]
    public sealed class RefuelAudio : MonoBehaviour
    {
        [SerializeField] private AudioClip _clip;
        [SerializeField] private AudioMixerGroup _output;
        [SerializeField, Range(0f, 1f)] private float _volume = 0.6f;

        private ToolController _tools;
        private SoundLoop _loop;

        public bool IsPlaying => _loop != null && _loop.IsPlaying;

        private void Start()
        {
            _tools = GetComponent<ToolController>();
            _loop = new SoundLoop(gameObject, _clip, _output, _volume);
        }

        private void LateUpdate() => _loop.Set(_tools.Refuel01 > 0f ? 1f : 0f);
    }
}
