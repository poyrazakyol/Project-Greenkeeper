namespace Greenkeeper.Core
{
    /// <summary>
    /// Payload of the OnMowerCutChanged channel (M.8.5a): the mower's cut
    /// height while it is the selected tool. The player HUD pairs it with the
    /// active league's ideal height window (ContractInfo).
    /// </summary>
    public struct MowerCutInfo
    {
        public bool MowerSelected;
        public float CutMm;
    }
}
