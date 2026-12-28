using System.Collections.Generic;
using Greenkeeper.Pitch;
using UnityEngine;
using UnityEngine.Rendering;

namespace Greenkeeper.Tools
{
    /// <summary>
    /// Push mower (TDD §4.2). Each held frame sweeps a capsule from the
    /// previous to the current deck position and writes both layers from that
    /// one stroke: CPU cells via MowSweep (height, pattern dir, cut stress) and
    /// GPU stamps (height to RT_GrassState.R with Min blend so the stamp can
    /// only shorten; direction to RT_Pattern.RG). Clippings fill the basket;
    /// a full basket stops cutting until emptied (hold-interact micro task —
    /// Phase 0 empties in place, a bin object is considered at MVP).
    /// </summary>
    public sealed class MowerTool : ITool
    {
        public ToolDefinitionSO Definition { get; private set; }

        public float CurrentCutHeightMm => Definition.cutHeightStepsMm[_stepIndex];
        public float BasketFill01 => Definition.basketCapacityL <= 0f
            ? 0f
            : Mathf.Clamp01(_basketFillL / Definition.basketCapacityL);
        public bool BasketFull => _basketFillL >= Definition.basketCapacityL;
        public float EmptyHoldProgress01 => Definition.basketEmptySeconds <= 0f
            ? 1f
            : Mathf.Clamp01(_emptyHoldSeconds / Definition.basketEmptySeconds);

        /// <summary>True while the blade turns: trigger held, room in the basket, fuel in the tank (feel/audio signal, F0.7).</summary>
        public bool IsEngaged { get; private set; }

        /// <summary>Tank of the mower (M.10d); null = never runs dry (tests, tools without fuel data).</summary>
        public FuelTank Fuel { get; set; }
        public bool FuelEmpty => Fuel != null && Fuel.IsEmpty;

        /// <summary>Wet grass fills the basket faster (weather, M.10d); 1 = dry.</summary>
        public float ClippingsMultiplier { get; set; } = 1f;

        /// <summary>
        /// Smoothed 0-1 cutting throughput — silent over already-mown grass,
        /// full when sweeping tall grass at speed. Drives the cutting swish.
        /// </summary>
        public float SmoothedCutRate01 { get; private set; }

        /// <summary>The turf has suffered from a cut that was too deep since the scene started.</summary>
        public bool StressedTurf { get; private set; }

        private readonly List<Vector2Int> _cellBuffer = new List<Vector2Int>(256);
        /// <summary>Tall blades farther apart than this are separate touches, not one long deep cut (a cell passes in ~0.1 s).</summary>
        private const float DeepGapSeconds = 0.25f;
        private float _deepSeconds;                       // how long the cut has been too deep
        private float _sinceDeep = float.MaxValue;        // since the last blade that was cut too deep
        private int _stepIndex;
        private float _basketFillL;
        private float _emptyHoldSeconds;
        private bool _hasPreviousPosition;
        private Vector3 _previousPosition;

        public MowerTool(ToolDefinitionSO definition)
        {
            Definition = definition;
            _stepIndex = Mathf.Clamp(definition.defaultStepIndex, 0, definition.cutHeightStepsMm.Length - 1);
        }

        /// <summary>
        /// Swaps the stats in place (M.5b shop upgrade). The tool instance
        /// survives, so listeners holding it (audio, camera feel, HUD) stay
        /// valid. Basket clippings are kept (clamped to the new capacity); the
        /// cut height stays at the nearest step of the new definition.
        /// </summary>
        public void SetDefinition(ToolDefinitionSO definition)
        {
            if (definition == null)
            {
                return;
            }
            float heightMm = CurrentCutHeightMm;
            Definition = definition;
            _stepIndex = NearestStep(definition.cutHeightStepsMm, heightMm);
            _basketFillL = Mathf.Min(_basketFillL, definition.basketCapacityL);
        }

        /// <summary>M.8 save: index into the definition's cut height steps.</summary>
        public int HeightStepIndex => _stepIndex;

        /// <summary>M.8 save: clippings in the basket (litres).</summary>
        public float BasketFillL => _basketFillL;

        /// <summary>
        /// M.8 load: restores the player-set cut step and the basket, clamped
        /// to the current definition (call after SetDefinition).
        /// </summary>
        public void RestoreRuntime(int heightStepIndex, float basketFillL)
        {
            _stepIndex = Mathf.Clamp(heightStepIndex, 0, Definition.cutHeightStepsMm.Length - 1);
            _basketFillL = Mathf.Clamp(basketFillL, 0f, Definition.basketCapacityL);
            _emptyHoldSeconds = 0f;
        }

        private static int HighestStep(float[] steps)
        {
            int highest = 0;
            for (int i = 1; i < steps.Length; i++)
            {
                highest = steps[i] > steps[highest] ? i : highest;
            }
            return highest;
        }

        private static int NearestStep(float[] steps, float value)
        {
            int best = 0;
            for (int i = 1; i < steps.Length; i++)
            {
                if (Mathf.Abs(steps[i] - value) < Mathf.Abs(steps[best] - value))
                {
                    best = i;
                }
            }
            return best;
        }

        public void OnEquip(ToolContext ctx)
        {
            _hasPreviousPosition = false;
        }

        public void OnUseHeld(ToolContext ctx, float dt)
        {
            Vector3 deckPosition = DeckPosition(ctx);
            if (!_hasPreviousPosition)
            {
                _previousPosition = deckPosition;
                _hasPreviousPosition = true;
            }

            // An empty tank stops the blade only: the mower still rolls.
            IsEngaged = !BasketFull && !FuelEmpty;
            float sweepCutMm = 0f;
            if (IsEngaged)
            {
                _sinceDeep += dt;
                _deepSeconds = _sinceDeep > DeepGapSeconds ? 0f : _deepSeconds + dt;
                sweepCutMm = Sweep(ctx, _previousPosition, deckPosition);
                Fuel?.Burn(dt);
            }
            _previousPosition = deckPosition;

            // EMA toward the instantaneous throughput; ~0.2 s response.
            float fullScale = Mathf.Max(Definition.cutRateFullScaleMmPerSec, 0.001f);
            float instantRate01 = Mathf.Clamp01(sweepCutMm / Mathf.Max(dt, 0.0001f) / fullScale);
            float blend = Mathf.Clamp01(dt / 0.2f);
            SmoothedCutRate01 = Mathf.Lerp(SmoothedCutRate01, instantRate01, blend);
        }

        public void OnUseReleased(ToolContext ctx)
        {
            // Next press starts a fresh stroke instead of sweeping the gap.
            _hasPreviousPosition = false;
            IsEngaged = false;
            SmoothedCutRate01 = 0f;
        }

        public void OnUnequip()
        {
            _hasPreviousPosition = false;
            _emptyHoldSeconds = 0f;
            IsEngaged = false;
            SmoothedCutRate01 = 0f;
        }

        /// <summary>Scroll/Q-E height step cycling, clamped at the ends.</summary>
        public void CycleHeightStep(int delta)
        {
            _stepIndex = Mathf.Clamp(_stepIndex + delta, 0, Definition.cutHeightStepsMm.Length - 1);
        }

        /// <summary>
        /// Advances the hold-to-empty micro task; call with the held time delta
        /// and reset via <see cref="ResetEmptyHold"/> when the key is released.
        /// Returns true the moment the basket empties.
        /// </summary>
        public bool TickEmptyHold(float dt)
        {
            if (_basketFillL <= 0f)
            {
                return false;
            }
            _emptyHoldSeconds += dt;
            if (_emptyHoldSeconds >= Definition.basketEmptySeconds)
            {
                _basketFillL = 0f;
                _emptyHoldSeconds = 0f;
                return true;
            }
            return false;
        }

        public void ResetEmptyHold()
        {
            _emptyHoldSeconds = 0f;
        }

        private Vector3 DeckPosition(in ToolContext ctx)
        {
            var forwardXz = new Vector3(ctx.PlayerForward.x, 0f, ctx.PlayerForward.z);
            forwardXz = forwardXz.sqrMagnitude < 1e-6f ? Vector3.forward : forwardXz.normalized;
            return ctx.PlayerPosition + forwardXz * Definition.mowForwardOffsetM;
        }

        /// <summary>Runs one capsule sweep; returns the total cut mm (for basket + audio).</summary>
        private float Sweep(in ToolContext ctx, Vector3 from, Vector3 to)
        {
            float radius = Definition.mowWidthM * 0.5f;
            var moveXz = new Vector2(to.x - from.x, to.z - from.z);
            Vector2 moveDir = moveXz.sqrMagnitude < 1e-8f
                ? new Vector2(ctx.PlayerForward.x, ctx.PlayerForward.z).normalized
                : moveXz.normalized;

            var cutParams = new MowCutParams { CutHeightMm = CurrentCutHeightMm, MoveDir = moveDir };
            // Nobody can do better than the highest setting.
            CutStressParams stress = _stepIndex < HighestStep(Definition.cutHeightStepsMm) ? Definition.ToCutStress() : default;
            bool pastGrace = _deepSeconds >= Definition.stressGraceSeconds;

            // CPU layer: the simulation/scoring authority.
            CapsuleCells.Collect(ctx.Grid, from, to, radius, _cellBuffer);
            var cells = ctx.Grid.Cells;
            float totalCutMm = 0f;
            for (int i = 0; i < _cellBuffer.Count; i++)
            {
                int index = ctx.Grid.IndexOf(_cellBuffer[i].x, _cellBuffer[i].y);
                cutParams.Stress = default;
                if (CutStress.HealthLoss(cells[index].GrassHeightMm, cutParams.CutHeightMm, stress) > 0 &&
                    CapsuleCells.InLane(ctx.Grid, _cellBuffer[i], to, moveDir, radius))
                {
                    _sinceDeep = 0f;
                    cutParams.Stress = pastGrace ? stress : default;
                }
                MowCutResult result = MowSweep.ApplyCut(cells[index], cutParams);
                cells[index] = result.Cell;
                totalCutMm += result.CutMm;
                StressedTurf |= result.Stressed;
            }

            float cellAreaM2 = ctx.Grid.CellSize * ctx.Grid.CellSize;
            _basketFillL = Mathf.Min(
                Definition.basketCapacityL,
                _basketFillL + totalCutMm * cellAreaM2 * Definition.clippingsLPerM2PerMm * ClippingsMultiplier);

            // GPU layer, same stroke (TDD §3.1 dual write, no readback).
            EmitStamps(ctx, from, to, radius, radius + Definition.visualStampRimM, moveDir);
            return totalCutMm;
        }

        private void EmitStamps(in ToolContext ctx, Vector3 from, Vector3 to, float radius, float stampRadius, Vector2 moveDir)
        {
            float heightNorm = CurrentCutHeightMm / GrassStateEncoding.MaxGrassHeightMm;
            float segmentLength = Vector3.Distance(from, to);
            float spacing = Mathf.Max(radius * 0.7f, 0.01f);
            int stampCount = Mathf.Max(1, Mathf.CeilToInt(segmentLength / spacing) + 1);

            for (int i = 0; i < stampCount; i++)
            {
                Vector3 position = stampCount == 1
                    ? to
                    : Vector3.Lerp(from, to, i / (float)(stampCount - 1));

                // Height: Min blend can only shorten — the GPU mirror of the
                // "write only if current > setting" rule.
                ctx.EnqueueStamp(new StampRequest
                {
                    Target = PitchRenderTarget.GrassState,
                    WorldPosition = position,
                    WorldRadius = stampRadius,
                    Value = new Color(heightNorm, 1f, 1f, 1f),
                    Hardness = 0.9f,
                    Mask = ColorWriteMask.Red,
                    BlendOp = BlendOp.Min
                });

                // Pattern: the roller lays direction wherever it passes (the
                // CPU records it only on cut cells — scoring vs. visuals).
                ctx.EnqueueStamp(new StampRequest
                {
                    Target = PitchRenderTarget.Pattern,
                    WorldPosition = position,
                    WorldRadius = stampRadius,
                    Value = new Color(moveDir.x, moveDir.y, 0f, 1f),
                    Hardness = 0.8f,
                    Mask = ColorWriteMask.Red | ColorWriteMask.Green,
                    BlendOp = BlendOp.Add
                });
            }
        }
    }
}
