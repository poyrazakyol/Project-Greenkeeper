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

        /// <summary>Whole-percent bucket used for change detection.</summary>
        public static int BasketPercent(float fill01)
        {
            float f = fill01 < 0f ? 0f : fill01 > 1f ? 1f : fill01;
            return (int)System.Math.Floor(f * 100f + 1e-4f);
        }
    }
}
