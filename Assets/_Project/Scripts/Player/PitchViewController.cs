using Greenkeeper.Core;
using Greenkeeper.Core.Events;
using Greenkeeper.Pitch;
using Greenkeeper.Tools;
using UnityEngine;

namespace Greenkeeper.Gameplay
{
    /// <summary>
    /// Pitch view (M.10b): while the key is held the field itself is coloured
    /// for the held tool — moisture, height, missing lines or bald spots — with
    /// the active league's limits. Letting go, changing the tool or opening a
    /// panel ends it; a new press is needed to start again. M.10c setting: one
    /// press opens, the next one closes. Also draws the ring
    /// where the hose water lands. Only pushes shader globals: the game logic
    /// and the HUD numbers never read the picture.
    /// </summary>
    [DefaultExecutionOrder(200)]
    public sealed class PitchViewController : MonoBehaviour
    {
        private static readonly int ViewId = Shader.PropertyToID("_GkView");
        private static readonly int AreaId = Shader.PropertyToID("_GkViewArea");
        private static readonly int RingId = Shader.PropertyToID("_GkHoseRing");

        [SerializeField] private PlayerInputProvider _input;
        [SerializeField] private ToolController _tools;
        [SerializeField] private InspectionController _inspection;
        [SerializeField] private StadiumDefinitionSO _stadium;
        [Tooltip("True while the view is shown; the HUD draws the legend.")]
        [SerializeField] private BoolEventChannelSO _shownChannel;
        [SerializeField, Min(0f)] private float _fadeSeconds = 0.12f;
        [SerializeField, Range(0f, 1f)] private float _hoseRingStrength = 0.65f;

        private Camera _camera;
        private int _tool = -1;
        private float _blend;

        public bool Shown { get; private set; }
        /// <summary>M.10c setting: press to open and close instead of holding.</summary>
        public bool Toggle { get; set; }

        /// <summary>Whether the view stays or goes on this frame; pure.</summary>
        public static bool Next(bool shown, bool toggle, bool blocked, bool toolChanged, bool pressedNow, bool held)
        {
            if (blocked || (shown && toolChanged))
            {
                return false;
            }
            return shown ? (toggle ? !pressedNow : held) : pressedNow;
        }

        private void OnEnable() => Clear();
        private void OnDisable()
        {
            SetShown(false);
            Clear();
        }

        private void LateUpdate()
        {
            if (_input == null || _input.Tablet == null || _tools == null || _tools.CurrentTool == null)
            {
                return;
            }
            int tool = _tools.CurrentToolIndex;
            bool blocked = _input.ModalOpen || _inspection == null || _inspection.ActiveLeague == null;
            bool next = Next(Shown, Toggle, blocked, tool != _tool, _input.Tablet.WasPressedThisFrame(), _input.Tablet.IsPressed());
            if (next && !Shown)
            {
                _tool = tool;
            }
            SetShown(next);

            float target = Shown ? 1f : 0f;
            _blend = _fadeSeconds > 0f
                ? Mathf.MoveTowards(_blend, target, Time.unscaledDeltaTime / _fadeSeconds)
                : target;
            if (_blend > 0f)
            {
                Vector4 view = Limits((HeldTool)_tool, _inspection.ActiveLeague.ToStandard(),
                    _tools.Repair.RepairDefinition.reseedAboveDamage);
                view.y = _blend;
                Shader.SetGlobalVector(ViewId, view);
                Shader.SetGlobalVector(AreaId, new Vector4(_stadium.pitchLengthM * 0.5f, _stadium.pitchWidthM * 0.5f, 0f, 0f));
            }
            else
            {
                Shader.SetGlobalVector(ViewId, Vector4.zero);
            }
            PushHoseRing((HeldTool)tool == HeldTool.Hose && !_input.ModalOpen);
        }

        /// <summary>x: shader mode (HeldTool order); z, w: the limits in RT_GrassState units.</summary>
        public static Vector4 Limits(HeldTool tool, in InspectionStandard s, int baldAboveDamage)
        {
            switch (tool)
            {
                case HeldTool.Mower:
                    return new Vector4(0f, 0f, GrassStateEncoding.HeightTo01(s.IdealHeightMinMm),
                        GrassStateEncoding.HeightTo01(s.IdealHeightMaxMm));
                case HeldTool.Hose:
                    return new Vector4(2f, 0f, s.MoistureMin / 100f, s.MoistureMax / 100f);
                case HeldTool.Fork:
                    return new Vector4(3f, 0f, s.DamageCellThreshold / 100f, baldAboveDamage / 100f);
                default:
                    return new Vector4(1f, 0f, 0f, 0f);
            }
        }

        private void PushHoseRing(bool held)
        {
            if (_camera == null)
            {
                _camera = Camera.main;
            }
            Vector4 ring = Vector4.zero;
            if (held && _camera != null)
            {
                HoseToolDefinitionSO hose = _tools.Hose.HoseDefinition;
                var ray = new Ray(_camera.transform.position, _camera.transform.forward);
                if (RepairTool.TryGroundHit(ray, hose.maxRangeM, out Vector3 hit))
                {
                    ring = new Vector4(hit.x, hit.z, hose.coneRadiusM, _hoseRingStrength);
                }
            }
            Shader.SetGlobalVector(RingId, ring);
        }

        private void SetShown(bool shown)
        {
            if (Shown == shown)
            {
                return;
            }
            Shown = shown;
            if (_shownChannel != null)
            {
                _shownChannel.Raise(shown);
            }
        }

        private void Clear()
        {
            _blend = 0f;
            Shader.SetGlobalVector(ViewId, Vector4.zero);
            Shader.SetGlobalVector(RingId, Vector4.zero);
        }
    }
}
