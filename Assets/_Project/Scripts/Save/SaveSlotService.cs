using System;
using System.Threading.Tasks;
using Greenkeeper.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Greenkeeper.Gameplay
{
    /// <summary>
    /// Main menu side of the save slot (M.8b). On start it decodes the slot
    /// on a worker task — the whole file, so a damaged or incompatible save
    /// is reported in the menu and never reaches the Stadium — and then
    /// starts the Stadium as a new game or Continue (GameSession hand-off).
    /// </summary>
    public sealed class SaveSlotService : MonoBehaviour
    {
        public enum SlotState
        {
            Reading,
            Empty,
            Ready,
            Unavailable
        }

        [SerializeField] private SaveRegistrySO _registry;

        private Task<(SaveReadResult result, SaveGame game)> _readTask;
        private bool _loading;

        public SlotState State { get; private set; } = SlotState.Reading;
        /// <summary>The decoded save (Ready) — applied by the Stadium on Continue.</summary>
        public SaveGame Game { get; private set; }
        /// <summary>A file exists (main or backup), readable or not — New Game asks before overwriting.</summary>
        public bool SlotFileExists { get; private set; }
        /// <summary>Player-facing reason when the slot cannot be continued, or the backup notice.</summary>
        public string Message { get; private set; } = "";
        public event Action StateChanged;

        private void Start()
        {
            string path = GameSession.SlotPath;
            SlotFileExists = SaveSlotStore.Exists(path);
            if (!SlotFileExists || _registry == null)
            {
                SetState(SlotState.Empty, "");
                return;
            }
            SaveCompatibility compat = _registry.BuildCompatibility();
            _readTask = Task.Run(() =>
            {
                SaveReadResult r = SaveCodec.Load(path, compat, out SaveGame g);
                return (r, g);
            });
        }

        private void Update()
        {
            if (_readTask == null || !_readTask.IsCompleted)
            {
                return;
            }
            Task<(SaveReadResult result, SaveGame game)> task = _readTask;
            _readTask = null;
            if (task.IsFaulted)
            {
                SetState(SlotState.Unavailable, SaveSlotStore.Describe(SaveLoadError.IoError));
                return;
            }
            (SaveReadResult result, SaveGame game) = task.Result;
            if (!result.Ok || game == null)
            {
                SetState(SlotState.Unavailable, SaveSlotStore.Describe(result.Error));
                return;
            }
            Game = game;
            SetState(SlotState.Ready, game.FromBackup
                ? $"Son kayıt okunamadı ({SaveSlotStore.Describe(game.MainError)}); yedekten (Gün {game.State.day}) devam edilecek."
                : "");
        }

        private void SetState(SlotState state, string message)
        {
            State = state;
            Message = message ?? "";
            StateChanged?.Invoke();
        }

        public bool CanContinue => State == SlotState.Ready && !_loading;

        public void Continue()
        {
            if (!CanContinue)
            {
                return;
            }
            _loading = true;
            GameSession.StartContinue(Game);
            GameSession.Notice = Message;
            SceneManager.LoadSceneAsync(GameSession.StadiumScene);
        }

        /// <summary>New career. The slot is not deleted: the first save overwrites it (the old one stays as .bak once).</summary>
        public void NewGame()
        {
            if (_loading)
            {
                return;
            }
            _loading = true;
            GameSession.StartNewGame();
            SceneManager.LoadSceneAsync(GameSession.StadiumScene);
        }

        public bool IsLoading => _loading;
    }
}
