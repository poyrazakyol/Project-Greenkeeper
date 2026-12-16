using System.IO;
using UnityEngine;

namespace Greenkeeper.Gameplay
{
    /// <summary>
    /// Scene-to-scene hand-off of how the Stadium should start (M.8): a new
    /// game (default — also when the Stadium scene is played directly in the
    /// editor) or Continue with an already decoded save. The menu decodes
    /// first, so a bad file is reported there and never reaches the scene.
    /// </summary>
    public static class GameSession
    {
        public enum StartMode
        {
            NewGame,
            Continue
        }

        public const string SlotFileName = "slot1.gksave";
        public const string MainMenuScene = "MainMenu";
        public const string StadiumScene = "Stadium";

        public static StartMode Mode { get; private set; } = StartMode.NewGame;

        /// <summary>Message for the player after loading (e.g. the backup was used); shown once.</summary>
        public static string Notice { get; set; } = "";

        /// <summary>
        /// Last save outcome of this run, carried across scene loads so the
        /// debug view still shows it after F9 / Continue (Poyraz, M.8a tour).
        /// </summary>
        public static bool HasLastOutcome { get; private set; }
        public static Greenkeeper.Core.SaveOutcome LastOutcome { get; private set; }

        public static void RecordOutcome(Greenkeeper.Core.SaveOutcome outcome)
        {
            LastOutcome = outcome;
            HasLastOutcome = true;
        }

        private static SaveGame _pending;

        /// <summary>Main thread only (persistentDataPath).</summary>
        public static string SlotPath => Path.Combine(Application.persistentDataPath, "Saves", SlotFileName);

        public static void StartNewGame()
        {
            Mode = StartMode.NewGame;
            _pending = null;
        }

        public static void StartContinue(SaveGame game)
        {
            Mode = game != null ? StartMode.Continue : StartMode.NewGame;
            _pending = game;
        }

        /// <summary>The save to apply, once; later scene loads start fresh unless set again.</summary>
        public static SaveGame ConsumePending()
        {
            SaveGame game = _pending;
            _pending = null;
            Mode = StartMode.NewGame;
            return game;
        }

        // Static state survives play sessions when domain reload is off.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Mode = StartMode.NewGame;
            _pending = null;
            Notice = "";
            HasLastOutcome = false;
            LastOutcome = default;
        }
    }
}
