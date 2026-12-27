using Greenkeeper.Core;
using Greenkeeper.Core.Events;
using Greenkeeper.Tools;
using UnityEngine;
using UnityEngine.Audio;

namespace Greenkeeper.Gameplay
{
    /// <summary>
    /// Divot fork feedback audio (M.6, polished): a short soil rustle (SFX_Fork_Poke, procedural fallback) on every
    /// stab of the poke animation while the fork is actually removing damage
    /// (silent on clean turf), a low "done" tick when the aimed spot reaches
    /// 0, and a brighter chime when OnRepairProgress reports the last bald
    /// spot repaired. Clips come from RepairToolDefinitionSO; empty fields
    /// fall back to the procedural placeholders (MowerAudio pattern).
    /// Runs in LateUpdate so it reads this frame's tool flags.
    /// </summary>
    [RequireComponent(typeof(ToolController))]
    public sealed class RepairAudio : MonoBehaviour
    {
        [SerializeField] private RepairProgressEventChannelSO _progressChannel;
        [Tooltip("M.10c: Effects group of GK_Mixer.")]
        [SerializeField] private AudioMixerGroup _output;
        [SerializeField] private float _pokeVolume = 0.55f;
        [SerializeField] private float _pitchJitter = 0.1f;
        [SerializeField] private float _completeVolume = 0.35f;
        [SerializeField] private float _chimeVolume = 0.6f;

        private ToolController _toolController;
        private AudioSource _source;
        private AudioClip[] _pokeClips;
        private AudioClip _completeClip;
        private AudioClip _chimeClip;
        private int _pokeIndex;

        /// <summary>0–1 from VisualOptions.WorkSounds (M.10b).</summary>
        public float WorkAmount { get; set; } = 1f;

        /// <summary>Counters for verification drivers.</summary>
        public int PokesPlayed { get; private set; }
        public int ChimesPlayed { get; private set; }

        private void Awake()
        {
            _toolController = GetComponent<ToolController>();
        }

        private void OnEnable()
        {
            if (_progressChannel != null)
            {
                _progressChannel.Subscribe(OnRepairProgress);
            }
        }

        private void OnDisable()
        {
            if (_progressChannel != null)
            {
                _progressChannel.Unsubscribe(OnRepairProgress);
            }
        }

        private void Start()
        {
            RepairToolDefinitionSO definition = _toolController.Repair.RepairDefinition;
            if (definition.pokeClip != null)
            {
                _pokeClips = new[] { definition.pokeClip };
            }
            else
            {
                // A few seeded variants so repeated pokes do not sound identical.
                _pokeClips = new AudioClip[3];
                for (int i = 0; i < _pokeClips.Length; i++)
                {
                    _pokeClips[i] = ProceduralAudioClips.CreateClip("SoilRustle_Procedural_" + i,
                        ProceduralAudioClips.GenerateSoilCrunchSamples(seed: 0x2545F491u + (uint)i * 7919u));
                }
            }
            _completeClip = definition.completeClip != null
                ? definition.completeClip
                : ProceduralAudioClips.CreateClip("RepairDone_Procedural",
                    ProceduralAudioClips.GenerateBeepSamples(330f, 0.18f));
            _chimeClip = ProceduralAudioClips.CreateClip("RepairChime_Procedural",
                ProceduralAudioClips.GenerateChimeSamples());

            _source = gameObject.AddComponent<AudioSource>();
            _source.outputAudioMixerGroup = _output;
            _source.playOnAwake = false;
            _source.spatialBlend = 0f; // player-attached, 2D
        }

        private void LateUpdate()
        {
            RepairTool fork = _toolController.Repair;
            if (_source == null || fork == null || !_toolController.RepairActive)
            {
                return;
            }

            if (_toolController.ForkStruckThisFrame && fork.RepairedThisFrame)
            {
                _source.pitch = 1f + Random.Range(-_pitchJitter, _pitchJitter);
                _source.PlayOneShot(_pokeClips[_pokeIndex++ % _pokeClips.Length], _pokeVolume * WorkAmount);
                PokesPlayed++;
            }

            if (fork.AimCellCompletedThisFrame)
            {
                _source.PlayOneShot(_completeClip, _completeVolume * WorkAmount);
            }
        }

        private void OnRepairProgress(RepairProgress progress)
        {
            if (!progress.JustCompleted || _source == null)
            {
                return;
            }
            _source.pitch = 1f;
            _source.PlayOneShot(_chimeClip, _chimeVolume * WorkAmount);
            ChimesPlayed++;
        }
    }
}
