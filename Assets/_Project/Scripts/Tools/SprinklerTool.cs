using Greenkeeper.Pitch;
using UnityEngine;

namespace Greenkeeper.Tools
{
    /// <summary>
    /// Fifth tool (M.10d): carries the owned sprinklers. Hold use to put one
    /// down at the aimed spot, hold interact beside one to take it back; one
    /// piece per hold. The watering itself runs in SprinklerSet, whatever
    /// tool is in hand. Without a kit from the shop the slot stays closed.
    /// </summary>
    public sealed class SprinklerTool : ITool
    {
        public ToolDefinitionSO Definition => null; // uses SprinklerDefinitionSO
        /// <summary>Owned kit; null = none bought yet.</summary>
        public SprinklerDefinitionSO Kit { get; private set; }
        public bool Owned => Kit != null;
        public SprinklerSet Set { get; } = new SprinklerSet();
        public int InHand => Kit == null ? 0 : Mathf.Max(0, Kit.count - Set.Placed.Count);

        public bool HasAim { get; private set; }
        public Vector3 AimPoint { get; private set; }
        /// <summary>The aimed spot can take a sprinkler.</summary>
        public bool CanPlace { get; private set; }
        /// <summary>One stands within reach of the player.</summary>
        public bool CanPickUp { get; private set; }
        /// <summary>0–1 while one is being put down or picked up.</summary>
        public float Handling01 { get; private set; }

        private float _placeHeld;
        private float _pickHeld;
        private bool _placeDone;
        private bool _pickDone;

        public void SetKit(SprinklerDefinitionSO kit)
        {
            if (kit != null)
            {
                Kit = kit;
            }
        }

        public void OnEquip(ToolContext ctx)
        {
            Reset();
            UpdateAim(ctx);
        }

        public void OnUnequip() => Reset();

        public void OnUseHeld(ToolContext ctx, float dt)
        {
            UpdateAim(ctx);
            if (_placeDone || !CanPlace)
            {
                _placeHeld = 0f;
                Handling01 = 0f;
                return;
            }
            if (Hold(ref _placeHeld, dt))
            {
                Set.Add(new Vector2(AimPoint.x, AimPoint.z));
                _placeDone = true; // the next one needs a new press
                UpdateAim(ctx);
            }
        }

        public void OnUseReleased(ToolContext ctx)
        {
            _placeHeld = 0f;
            _placeDone = false;
            Handling01 = 0f;
        }

        /// <summary>Interact key, every frame while the tool is in hand.</summary>
        public void TickPickUp(ToolContext ctx, bool held, float dt)
        {
            if (!held)
            {
                if (_pickHeld > 0f)
                {
                    Handling01 = 0f;
                }
                _pickHeld = 0f;
                _pickDone = false;
                return;
            }
            int near = Near(ctx);
            if (_pickDone || near < 0)
            {
                _pickHeld = 0f;
                return;
            }
            if (Hold(ref _pickHeld, dt))
            {
                Set.RemoveAt(near);
                _pickDone = true;
                UpdateAim(ctx);
            }
        }

        public void UpdateAim(ToolContext ctx)
        {
            Vector3 hit = Vector3.zero;
            HasAim = Kit != null && RepairTool.TryGroundHit(ctx.LookRay, Kit.placeRangeM, out hit);
            AimPoint = hit;
            CanPlace = HasAim && InHand > 0 && ctx.Grid.TryWorldToCell(hit, out _, out _)
                && Set.Nearest(new Vector2(hit.x, hit.z), Kit.minSpacingM) < 0;
            CanPickUp = Near(ctx) >= 0;
        }

        private int Near(in ToolContext ctx) =>
            Kit == null ? -1 : Set.Nearest(new Vector2(ctx.PlayerPosition.x, ctx.PlayerPosition.z), Kit.pickUpReachM);

        /// <summary>Counts a hold; true once it is complete.</summary>
        private bool Hold(ref float held, float dt)
        {
            held += dt;
            bool done = held >= Kit.handlingSeconds;
            Handling01 = done ? 0f : Mathf.Clamp01(held / Kit.handlingSeconds);
            if (done)
            {
                held = 0f;
            }
            return done;
        }

        private void Reset()
        {
            _placeHeld = _pickHeld = 0f;
            _placeDone = _pickDone = false;
            Handling01 = 0f;
        }
    }
}
