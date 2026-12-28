using System;

namespace Greenkeeper.Tools
{
    /// <summary>
    /// Mower fuel (GDD §3.2.7, M.10d). Measured in seconds of cutting: it
    /// burns while the blade turns (trigger held); pushing the mower to the
    /// next strip or to the shed costs nothing.
    /// Full every morning. An empty mower still rolls but does not cut.
    /// Pure, no Unity dependency.
    /// </summary>
    public sealed class FuelTank
    {
        public float CapacitySeconds { get; private set; }
        public float Seconds { get; private set; }

        public FuelTank(float capacitySeconds)
        {
            CapacitySeconds = Math.Max(0f, capacitySeconds);
            Seconds = CapacitySeconds;
        }

        /// <summary>No tank data (capacity 0) = the mower never runs dry.</summary>
        public bool IsUnlimited => CapacitySeconds <= 0f;
        public bool IsEmpty => !IsUnlimited && Seconds <= 0f;
        public float Fill01 => IsUnlimited ? 1f : Seconds / CapacitySeconds;

        public void Burn(float cuttingSeconds)
        {
            if (!IsUnlimited)
            {
                Seconds = Math.Max(0f, Seconds - Math.Max(0f, cuttingSeconds));
            }
        }

        public void Refill() => Seconds = CapacitySeconds;

        /// <summary>A new mower comes with the same share of fuel in its own tank.</summary>
        public void SetCapacity(float capacitySeconds)
        {
            float fill = Fill01;
            CapacitySeconds = Math.Max(0f, capacitySeconds);
            Seconds = CapacitySeconds * fill;
        }

        /// <summary>Load: the saved level, clamped to the tank.</summary>
        public void Restore(float seconds) => Seconds = Math.Min(CapacitySeconds, Math.Max(0f, seconds));
    }
}
