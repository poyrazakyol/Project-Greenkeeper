using UnityEngine;

namespace Greenkeeper.Tools
{
    /// <summary>
    /// The interact key with the mower in hand (M.10d): refuel at the shed
    /// when the tank is not full, else empty the basket. The job is picked
    /// when the key goes down and kept until it is released, so one long hold
    /// never runs from the tank into the basket. Pure; EditMode tested.
    /// </summary>
    public sealed class MowerServiceHold
    {
        private enum Job
        {
            None,
            Refuel,
            Basket
        }

        private Job _job;
        private float _refuelHeld;

        /// <summary>0–1 while refuelling, else 0.</summary>
        public float RefuelProgress01 { get; private set; }

        public static bool CanRefuel(MowerTool mower, bool atFuelPoint) =>
            atFuelPoint && mower.Fuel != null && !mower.Fuel.IsUnlimited && mower.Fuel.Seconds < mower.Fuel.CapacitySeconds;

        /// <summary>One frame of the key; true on the frame the tank is full again.</summary>
        public bool Tick(MowerTool mower, bool pressedThisFrame, bool held, bool atFuelPoint, float dt, float refuelSeconds)
        {
            if (!held)
            {
                Cancel(mower);
                return false;
            }
            bool canRefuel = CanRefuel(mower, atFuelPoint);
            if (pressedThisFrame)
            {
                _job = canRefuel ? Job.Refuel : Job.Basket;
            }
            if (_job == Job.Basket)
            {
                mower.TickEmptyHold(dt);
                return false;
            }
            if (_job != Job.Refuel)
            {
                return false;
            }
            if (!canRefuel)
            {
                Cancel(mower); // walked away
                return false;
            }
            _refuelHeld += dt;
            RefuelProgress01 = Mathf.Clamp01(_refuelHeld / Mathf.Max(refuelSeconds, 0.01f));
            if (RefuelProgress01 < 1f)
            {
                return false;
            }
            mower.Fuel.Refill();
            Cancel(mower);
            return true;
        }

        public void Cancel(MowerTool mower)
        {
            _job = Job.None;
            _refuelHeld = 0f;
            RefuelProgress01 = 0f;
            mower.ResetEmptyHold();
        }
    }
}
