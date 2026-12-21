namespace Greenkeeper.Gameplay
{
    /// <summary>
    /// Pure player speed rule (M.8.5a, Poyraz decision). The equipped tool's
    /// multiplier scales the WORK (walk) speed. While a push tool (mower,
    /// liner) is in use — trigger held — sprint does nothing: pushing happens
    /// at walking pace. Otherwise sprint is free for getting from one place to
    /// another, but the multiplier never inflates it: sprint is the plain run
    /// speed, or the work speed when that is already faster (Elite mower).
    /// No UnityEngine dependency; EditMode tested.
    /// </summary>
    public static class MoveSpeedRule
    {
        public static float Resolve(float walkSpeed, float sprintSpeed, float toolMultiplier,
            bool sprintHeld, bool pushToolInUse)
        {
            float multiplier = toolMultiplier > 0f ? toolMultiplier : 1f;
            float work = walkSpeed * multiplier;
            if (pushToolInUse || !sprintHeld)
            {
                return work;
            }
            return sprintSpeed > work ? sprintSpeed : work;
        }
    }
}
