namespace Greenkeeper.Core
{
    /// <summary>
    /// Payload of the OnMowerCutChanged channel (M.8.5a): the mower's cut
    /// height while it is the selected tool. The player HUD pairs it with the
    /// active league's ideal height window (ContractInfo).
    /// M.9-UI: also the grass basket fill, so the player HUD can show it once
    /// F6 hides the debug readouts. Read-only report; the sender raises it
    /// only when the fill crosses a whole percent (no per-frame events).
    /// </summary>
    public struct MowerCutInfo
    {
        public bool MowerSelected;
        public float CutMm;
        /// <summary>Basket fill 0..1 (M.9-UI).</summary>
        public float BasketFill01;
        /// <summary>Basket full: the mower stops collecting (M.9-UI).</summary>
        public bool BasketFull;

        /// <summary>The mower has a tank (M.10d); the fields below count only then.</summary>
        public bool HasFuel;
        /// <summary>Seconds of cutting left.</summary>
        public float FuelSeconds;
        public float Fuel01;
        /// <summary>Time to walk to the shed (FuelTanksSO.warningSeconds).</summary>
        public bool FuelLow;
        public bool FuelEmpty;
        /// <summary>At the shed with room in the tank: the interact key refuels.</summary>
        public bool CanRefuel;
        /// <summary>0–1 while refuelling.</summary>
        public float Refuel01;

        /// <summary>One report only: the player just wore the turf with a deep cut for the first time in the career.</summary>
        public bool FirstStress;

        /// <summary>Whether the HUD would look the same (no per-frame events while mowing).</summary>
        public bool SameOnHud(in MowerCutInfo o) =>
            MowerSelected == o.MowerSelected && System.Math.Abs(CutMm - o.CutMm) < 1e-3f &&
            BasketFull == o.BasketFull && BasketPercent(BasketFill01) == BasketPercent(o.BasketFill01) &&
            HasFuel == o.HasFuel && WholeSeconds(FuelSeconds) == WholeSeconds(o.FuelSeconds) &&
            FuelLow == o.FuelLow && FuelEmpty == o.FuelEmpty && CanRefuel == o.CanRefuel &&
            BasketPercent(Refuel01) == BasketPercent(o.Refuel01) && FirstStress == o.FirstStress;

        /// <summary>Shown seconds: rounded up, so 0 means empty.</summary>
        public static int WholeSeconds(float seconds) => (int)System.Math.Ceiling(seconds);

        /// <summary>Whole-percent bucket used for change detection.</summary>
        public static int BasketPercent(float fill01)
        {
            float f = fill01 < 0f ? 0f : fill01 > 1f ? 1f : fill01;
            return (int)System.Math.Floor(f * 100f + 1e-4f);
        }
    }
}
