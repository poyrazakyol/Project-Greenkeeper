using Greenkeeper.Core;
using Greenkeeper.Core.Events;
using Greenkeeper.Gameplay;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace Greenkeeper.UI
{
    /// <summary>
    /// Season report card (M.8.5b), UI Toolkit in the report card's style.
    /// Opens on OnSeasonCompleted (raised once, when time runs after the
    /// final season match's morning): "SEZON TAMAMLANDI", club and league,
    /// a large season grade (the average through the league's report card
    /// thresholds) with its score, and the match list with grades in the
    /// ART_DIRECTION §7 status colours. Modal: pauses time and suspends
    /// input on OnUiModalChanged. "Oynamaya devam et" / Enter closes it;
    /// "Ana menü" saves and leaves like the pause menu's "Kaydet ve Ana
    /// Menü". Closing is reported on OnSeasonScreenClosed before any save,
    /// so the saved slot no longer has the card pending.
    /// </summary>
    public sealed class SeasonCompleteScreen : MonoBehaviour
    {
        [SerializeField] private UIDocument _document;
        [SerializeField] private TimeSystem _timeSystem;
        [SerializeField] private SeasonCompletedEventChannelSO _completedChannel;
        [SerializeField] private BoolEventChannelSO _screenClosedChannel;
        [SerializeField] private BoolEventChannelSO _uiModalChannel;
        [SerializeField] private SaveRequestEventChannelSO _saveRequestedChannel;
        [SerializeField] private SaveCompletedEventChannelSO _saveCompletedChannel;

        private VisualElement _root;
        private Label _subtitle;
        private Label _grade;
        private Label _score;
        private Label _stats;
        private VisualElement _matches;
        private Label _income;
        private Label _partial;
        private Label _message;
        private Button _continue;
        private Button _mainMenu;
        private bool _pausedByScreen;
        private bool _saving;
        private int _shownFrame = -1;

        public bool IsOpen { get; private set; }

        private void OnEnable()
        {
            if (_completedChannel != null)
            {
                _completedChannel.Subscribe(Show);
            }
            if (_saveCompletedChannel != null)
            {
                _saveCompletedChannel.Subscribe(OnSaveCompleted);
            }
        }

        private void OnDisable()
        {
            if (_completedChannel != null)
            {
                _completedChannel.Unsubscribe(Show);
            }
            if (_saveCompletedChannel != null)
            {
                _saveCompletedChannel.Unsubscribe(OnSaveCompleted);
            }
            if (_continue != null)
            {
                _continue.clicked -= Continue;
            }
            if (_mainMenu != null)
            {
                _mainMenu.clicked -= LeaveToMainMenu;
            }
            _root = null;
        }

        private void Start()
        {
            Bind();
            SetVisible(false);
        }

        private bool Bind()
        {
            if (_root != null)
            {
                return true;
            }
            if (_document == null || _document.rootVisualElement == null)
            {
                return false;
            }
            VisualElement root = _document.rootVisualElement.Q<VisualElement>("season-root");
            if (root == null)
            {
                return false;
            }
            _root = root;
            _subtitle = root.Q<Label>("subtitle");
            _grade = root.Q<Label>("season-grade");
            _score = root.Q<Label>("season-score");
            _stats = root.Q<Label>("season-stats");
            _matches = root.Q<VisualElement>("matches");
            _income = root.Q<Label>("season-income");
            _partial = root.Q<Label>("partial-note");
            _message = root.Q<Label>("message");
            _continue = root.Q<Button>("continue");
            if (_continue != null)
            {
                _continue.clicked += Continue;
            }
            _mainMenu = root.Q<Button>("main-menu");
            if (_mainMenu != null)
            {
                _mainMenu.clicked += LeaveToMainMenu;
            }
            return true;
        }

        private void Show(SeasonSummary summary)
        {
            if (IsOpen || !Bind())
            {
                if (!IsOpen)
                {
                    Debug.LogWarning("[SeasonCard] UI document not ready; season card skipped.");
                }
                return;
            }
            _subtitle.text = SeasonCardText.Subtitle(summary);
            _grade.text = SeasonCardText.Grade(summary);
            bool hasMatches = summary.Matches != null && summary.Matches.Length > 0;
            if (hasMatches)
            {
                GradeStyle.Apply(_grade, summary.SeasonGrade);
            }
            else
            {
                GradeStyle.Clear(_grade); // "—": no grade, no status colour
            }
            _score.text = SeasonCardText.Score(summary);
            _stats.text = SeasonCardText.Stats(summary);
            _income.text = SeasonCardText.TotalIncome(summary);
            SetShown(_partial, summary.PartialLog);
            _message.text = "";

            _matches.Clear();
            if (summary.Matches != null)
            {
                foreach (SeasonMatchEntry m in summary.Matches)
                {
                    _matches.Add(BuildRow(m));
                }
            }

            if (_timeSystem != null && !_timeSystem.Paused)
            {
                _timeSystem.Paused = true;
                _pausedByScreen = true;
            }
            _shownFrame = Time.frameCount;
            IsOpen = true;
            SetButtonsEnabled(true);
            SetVisible(true);
            if (_uiModalChannel != null)
            {
                _uiModalChannel.Raise(true);
            }
        }

        private void Update()
        {
            if (!IsOpen || _saving || Time.frameCount == _shownFrame)
            {
                return;
            }
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null &&
                (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame))
            {
                Continue();
            }
        }

        private void Continue()
        {
            if (!IsOpen || _saving)
            {
                return;
            }
            IsOpen = false;
            SetVisible(false);
            if (_screenClosedChannel != null)
            {
                _screenClosedChannel.Raise(false);
            }
            if (_pausedByScreen && _timeSystem != null)
            {
                _timeSystem.Paused = false;
            }
            _pausedByScreen = false;
            if (_uiModalChannel != null)
            {
                _uiModalChannel.Raise(false);
            }
        }

        /// <summary>Pause menu's "Kaydet ve Ana Menü" path; the card is marked seen first.</summary>
        private void LeaveToMainMenu()
        {
            if (!IsOpen || _saving || _saveRequestedChannel == null)
            {
                return;
            }
            if (_screenClosedChannel != null)
            {
                _screenClosedChannel.Raise(true);
            }
            _saving = true;
            SetButtonsEnabled(false);
            _message.text = "Kaydediliyor…";
            _saveRequestedChannel.Raise(SaveReason.Menu);
        }

        private void OnSaveCompleted(SaveOutcome outcome)
        {
            if (!_saving || outcome.Reason != SaveReason.Menu)
            {
                return;
            }
            _saving = false;
            if (!outcome.Success)
            {
                _message.text = "Kaydedilemedi: " + outcome.Error;
                SetButtonsEnabled(true);
                return;
            }
            AudioListener.pause = false;
            // The modal stays raised: the scene is unloading, the cursor stays free for the menu.
            SceneManager.LoadScene(GameSession.MainMenuScene);
        }

        private static VisualElement BuildRow(in SeasonMatchEntry m)
        {
            var row = new VisualElement();
            row.AddToClassList("season-row");
            row.Add(Cell(SeasonCardText.MatchDay(m), "season-day"));
            row.Add(Cell(SeasonCardText.MatchTier(m), "season-tier"));

            var barTrack = new VisualElement();
            barTrack.AddToClassList("item-bar");
            var barFill = new VisualElement();
            barFill.AddToClassList("item-bar-fill");
            barFill.style.width = Length.Percent(Mathf.Clamp(m.Score, 0f, 100f));
            GradeStyle.Apply(barFill, m.Grade);
            barTrack.Add(barFill);
            row.Add(barTrack);

            row.Add(Cell(SeasonCardText.MatchScore(m), "item-score"));
            Label grade = Cell(InspectionGradeText.ToLabel(m.Grade), "item-grade");
            GradeStyle.Apply(grade, m.Grade);
            row.Add(grade);
            row.Add(Cell(SeasonCardText.MatchIncome(m), "season-income-cell"));
            return row;
        }

        private static Label Cell(string text, string cls)
        {
            var label = new Label(text);
            label.AddToClassList(cls);
            return label;
        }

        private void SetButtonsEnabled(bool enabled)
        {
            _continue?.SetEnabled(enabled);
            _mainMenu?.SetEnabled(enabled);
        }

        private static void SetShown(VisualElement element, bool shown)
        {
            if (element != null)
            {
                element.style.display = shown ? DisplayStyle.Flex : DisplayStyle.None;
            }
        }

        private void SetVisible(bool visible)
        {
            if (_root != null)
            {
                _root.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
            }
        }
    }
}
