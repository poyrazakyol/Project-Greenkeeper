using UnityEngine;

namespace Greenkeeper.Gameplay
{
    /// <summary>
    /// How hard the mower works right now (M.10b), from the litres that really
    /// entered the basket. The grid is cut cell by cell, so single frames are
    /// all or nothing; the inflow is averaged over a short time instead, which
    /// also makes it independent of the frame rate. Pure, EditMode tested.
    /// </summary>
    public sealed class CutLoadMeter
    {
        private const float AverageSeconds = 0.3f;

        private float _lastLitres = -1f;
        private float _litresPerSecond;

        public float Load01 { get; private set; }

        public float Tick(float basketLitres, bool engaged, float dt, float fullLitresPerSecond)
        {
            // Emptying or loading a save lowers or jumps the fill: no inflow.
            float inflow = engaged && _lastLitres >= 0f ? Mathf.Max(basketLitres - _lastLitres, 0f) : 0f;
            _lastLitres = basketLitres;
            if (dt <= 0f)
            {
                return Load01;
            }
            float keep = Mathf.Exp(-dt / AverageSeconds);
            _litresPerSecond = _litresPerSecond * keep + inflow * (1f - keep) / dt;
            if (!engaged)
            {
                _litresPerSecond = 0f;
            }
            Load01 = Mathf.Clamp01(_litresPerSecond / Mathf.Max(fullLitresPerSecond, 0.01f));
            return Load01;
        }
    }
}
