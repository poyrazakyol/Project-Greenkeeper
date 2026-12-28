namespace Greenkeeper.Core
{
    /// <summary>Bird's-eye picture of the pitch at a match inspection (M.10d). Picture only; no rule reads it.</summary>
    public struct SeasonPhoto
    {
        public int Day;
        public int Tier;
        public byte[] Jpg;

        public bool IsEmpty => Jpg == null || Jpg.Length == 0;
    }
}
