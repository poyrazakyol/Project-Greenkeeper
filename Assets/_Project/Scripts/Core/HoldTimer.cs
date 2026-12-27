namespace Greenkeeper.Core
{
    /// <summary>
    /// Hold-to-confirm rule for keys that must not fire by accident (M.10b:
    /// end the day, back to the start point). Pure: the caller passes the key
    /// state. A hold needs a fresh press, fires once and then waits for the
    /// next press, so a key kept down never fires twice.
    /// </summary>
    public struct HoldTimer
    {
        private float _held;
        private bool _armed;

        /// <summary>Share of the hold time reached, 0–1 (0 while idle).</summary>
        public float Progress01 { get; private set; }

        /// <summary>Returns true on the frame the hold completes.</summary>
        public bool Tick(bool pressedThisFrame, bool isPressed, bool blocked, float deltaSeconds, float holdSeconds)
        {
            if (blocked || !isPressed)
            {
                Reset();
                return false;
            }
            if (pressedThisFrame)
            {
                _armed = true;
                _held = 0f;
            }
            if (!_armed)
            {
                return false;
            }
            _held += deltaSeconds;
            if (_held >= holdSeconds)
            {
                Reset();
                return true;
            }
            Progress01 = _held / holdSeconds;
            return false;
        }

        public void Reset()
        {
            _held = 0f;
            _armed = false;
            Progress01 = 0f;
        }
    }
}
