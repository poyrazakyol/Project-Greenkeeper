using UnityEngine;

namespace Greenkeeper.Gameplay
{
    /// <summary>
    /// Divot fork poke cycle (M.6 polish, visual only): lift → fast stab →
    /// short hold in the ground → quick pull-out that overshoots (recoil) →
    /// settle. Pure function of the cycle phase so it is testable and the
    /// poke sound can fire exactly on the stab (<see cref="StrikePhase"/>).
    /// Continuous: phase 0 and 1 both give the rest pose.
    /// </summary>
    public static class ForkPokeAnimation
    {
        private const float LiftEnd = 0.28f;
        private const float StabEnd = 0.40f;
        private const float HoldEnd = 0.55f;
        private const float RecoilEnd = 0.70f;

        private const float LiftTiltDeg = -4f;   // handle leans back on the wind-up
        private const float StabTiltDeg = 6f;    // and drives forward into the stab
        private const float RecoilTiltDeg = -8f; // kicks back on the pull-out

        /// <summary>Phase at which the tines reach full depth — the moment of the "thud".</summary>
        public const float StrikePhase = StabEnd;

        /// <param name="phase01">Cycle phase, wrapped to 0–1.</param>
        /// <param name="depthM">How deep the tines go below the aim point.</param>
        /// <param name="liftM">Wind-up height above the aim point.</param>
        /// <param name="recoilM">Overshoot above the aim point on the pull-out.</param>
        /// <param name="offsetY">Vertical offset of the tine tips (m, up positive).</param>
        /// <param name="tiltDeg">Extra handle tilt about the fork's X axis (deg).</param>
        public static void Evaluate(float phase01, float depthM, float liftM, float recoilM,
            out float offsetY, out float tiltDeg)
        {
            float p = Mathf.Repeat(phase01, 1f);
            if (p < LiftEnd)
            {
                float u = EaseOut(p / LiftEnd);
                offsetY = liftM * u;
                tiltDeg = LiftTiltDeg * u;
            }
            else if (p < StabEnd)
            {
                float u = EaseIn((p - LiftEnd) / (StabEnd - LiftEnd));
                offsetY = Mathf.Lerp(liftM, -depthM, u);
                tiltDeg = Mathf.Lerp(LiftTiltDeg, StabTiltDeg, u);
            }
            else if (p < HoldEnd)
            {
                offsetY = -depthM;
                tiltDeg = StabTiltDeg;
            }
            else if (p < RecoilEnd)
            {
                float u = EaseOut((p - HoldEnd) / (RecoilEnd - HoldEnd));
                offsetY = Mathf.Lerp(-depthM, recoilM, u);
                tiltDeg = Mathf.Lerp(StabTiltDeg, RecoilTiltDeg, u);
            }
            else
            {
                float u = Mathf.SmoothStep(0f, 1f, (p - RecoilEnd) / (1f - RecoilEnd));
                offsetY = Mathf.Lerp(recoilM, 0f, u);
                tiltDeg = Mathf.Lerp(RecoilTiltDeg, 0f, u);
            }
        }

        /// <summary>True when the cycle passed the strike phase between the two times.</summary>
        public static bool CrossedStrike(float previousTime, float time, float periodSeconds)
        {
            if (time <= previousTime || periodSeconds <= 0f)
            {
                return false;
            }
            float offset = StrikePhase * periodSeconds;
            return Mathf.FloorToInt((time - offset) / periodSeconds) !=
                   Mathf.FloorToInt((previousTime - offset) / periodSeconds);
        }

        private static float EaseOut(float u) => 1f - (1f - u) * (1f - u);
        private static float EaseIn(float u) => u * u;
    }
}
