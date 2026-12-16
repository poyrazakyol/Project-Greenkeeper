namespace Greenkeeper.UI
{
    /// <summary>When Esc may open the pause menu (M.8b); pure, EditMode tested.</summary>
    public static class PauseMenuRules
    {
        /// <summary>
        /// Only over running time and never over another modal screen (report
        /// card, contract panel, shop, morning summary pause) — the shop's [B]
        /// rule. A save in flight also blocks it.
        /// </summary>
        public static bool CanOpen(bool alreadyOpen, bool otherModalOpen, bool timePaused, bool saving)
        {
            return !alreadyOpen && !otherModalOpen && !timePaused && !saving;
        }
    }
}
