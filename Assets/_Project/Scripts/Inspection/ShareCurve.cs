namespace Greenkeeper.Gameplay
{
    /// <summary>
    /// Pure share → credit curve of the area items (M.8.5a, Poyraz decision).
    /// A share is the in-pitch mean of a per-cell score in [0,1] (grass in
    /// band, grass in the ideal window, moisture in range). Piecewise linear
    /// and monotone: 0 → <c>kneeCredit</c> at <c>kneeShare</c> (the "A share"),
    /// then on to 1 at <c>fullShare</c> (the "A+ share", clearly higher).
    /// Never above 1: work beyond the full share earns nothing more.
    /// Degenerate parameters (full share ≤ 0, as in a default struct) mean
    /// the identity: credit = share. No UnityEngine dependency.
    /// </summary>
    public static class ShareCurve
    {
        public static float Evaluate(float share, float kneeShare, float kneeCredit, float fullShare)
        {
            float s = Clamp01(share);
            if (fullShare <= 0f)
            {
                return s;
            }
            float full = fullShare > 1f ? 1f : fullShare;
            float knee = kneeShare <= 0f ? 0f : (kneeShare >= full ? full : kneeShare);
            float credit = Clamp01(kneeCredit);
            if (s >= full)
            {
                return 1f;
            }
            if (s <= knee)
            {
                return knee <= 0f ? credit : credit * (s / knee);
            }
            return credit + (1f - credit) * ((s - knee) / (full - knee));
        }

        private static float Clamp01(float v) => v < 0f ? 0f : (v > 1f ? 1f : v);
    }
}
