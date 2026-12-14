namespace Greenkeeper.Debugging
{
    /// <summary>
    /// One switch for every debug view (M.5b, demo/video): while Hidden, each
    /// debug HUD's OnGUI returns early and the F1 overlay quad is hidden.
    /// Debug keys keep working; only drawing stops. Internal to the debug
    /// assembly — not a game system, so no event channel is involved.
    /// The player HUD, report card and other game UI are not affected.
    /// Toggled by DebugHudToggle ([F6]).
    /// </summary>
    internal static class DebugHudVisibility
    {
        public static bool Hidden { get; set; }
    }
}
