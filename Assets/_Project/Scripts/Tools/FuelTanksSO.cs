using System;
using UnityEngine;

namespace Greenkeeper.Tools
{
    /// <summary>
    /// Fuel data of every mower in one place (GDD §3.2.7, M.10d): how long
    /// each tank cuts, how long refuelling takes and when the HUD warns. The
    /// warning is a time, not a share: it must be enough to walk from the far
    /// end of the pitch to the shed, whatever the tank size.
    /// </summary>
    [CreateAssetMenu(menuName = "Greenkeeper/Fuel Tanks", fileName = "FuelTanks_New")]
    public sealed class FuelTanksSO : ScriptableObject
    {
        [Serializable]
        public struct Tank
        {
            public ToolDefinitionSO mower;
            [Tooltip("Seconds of cutting on a full tank. 0 = never runs dry.")]
            [Min(0f)] public float seconds;
        }

        public Tank[] tanks = Array.Empty<Tank>();
        [Tooltip("Seconds the interact key is held at the shed to fill up.")]
        [Min(0.1f)] public float refuelHoldSeconds = 2f;
        [Tooltip("The HUD warns when this many seconds of cutting are left.")]
        [Min(0f)] public float warningSeconds = 30f;
        [Tooltip("How near the fuel point the player must stand (m).")]
        [Min(0.5f)] public float reachM = 3f;

        /// <summary>Tank of a mower; one that is not listed never runs dry (0).</summary>
        public float SecondsFor(ToolDefinitionSO mower)
        {
            foreach (Tank tank in tanks)
            {
                if (tank.mower == mower && mower != null)
                {
                    return tank.seconds;
                }
            }
            return 0f;
        }
    }
}
