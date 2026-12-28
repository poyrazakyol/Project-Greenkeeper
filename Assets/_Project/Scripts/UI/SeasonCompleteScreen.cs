using System.Collections.Generic;
using Greenkeeper.Core;
using Greenkeeper.Core.Events;
using Greenkeeper.Gameplay;
using UnityEngine;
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
    /// M.9-UI: the report card's form on a wider paper — match list in ink,
    /// the season grade as a large stamp (ART_DIRECTION §7.1); same entrance
    /// as the report card, the first Enter or Esc during it only finishes it.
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
        [Tooltip("M.9-UI: played when the stamp lands. Empty = silent.")]
        [SerializeField] private AudioClip _stampClip;
        [SerializeField] private AudioSource _sfx;
        [SerializeField] private PanelKeyRouter _keys;

        private PanelEntry _panel;
        private VisualElement _root;
        private Label _subtitle;
        private Label _grade;
        private Label _score;
        private Label _stats;
        private VisualElement _matches;
        private VisualElement _photos;
        private VisualElement _scroll;
        private readonly List<Texture2D> _pictures = new List<Texture2D>();
        private Label _income;
        private Label _partial;
        private Label _message;
        private Button _continue;
        private Button _mainMenu;
        private StampElement _stamp;
        private DocumentReveal _reveal;
        private readonly List<VisualElement> _inkLines = new List<VisualElement>();
        private bool _pausedByScreen;
        private bool _saving;

        public bool IsOpen { get; private set; }
        public bool IsAnimating => _reveal != null && _reveal.IsPlaying;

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
            _photos = root.Q<VisualElement>("photos");
            _scroll = root.Q<VisualElement>("matches-scroll");
            _income = root.Q<Label>("season-income");
            _partial = root.Q<Label>("partial-note");
            _message = root.Q<Label>("message");
            _stamp = root.Q<StampElement>("hero");
            _reveal = new DocumentReveal(root, root.Q<VisualElement>("sheet"), root.Q<VisualElement>("board"));
            DocumentReveal.AddCover(_score);
            DocumentReveal.AddCover(_income);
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
            _panel = new PanelEntry("season-card")
            {
                Root = root,
                DefaultFocus = () => _continue,
                Primary = Continue,
                Cancel = Continue,
                IsAnimating = () => _reveal.IsPlaying,
                FinishAnimation = _reveal.Finish,
                EscapeFinishesAnimation = true,
            };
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
            // The stamp keeps its own red; the season score field takes the paper status colour.
            _score.text = SeasonCardText.Score(summary);
            if (hasMatches)
            {
                GradeStyle.Apply(_score, summary.SeasonGrade);
            }
            else
            {
                GradeStyle.Clear(_score); // "—": no grade, no status colour
            }
            if (_stamp != null)
            {
                _stamp.TopText = SeasonCardText.GradeCaption;
                _stamp.BottomText = SeasonCardText.Score(summary);
            }
            _stats.text = SeasonCardText.Stats(summary);
            _income.text = SeasonCardText.TotalIncome(summary);
            SetShown(_partial, summary.PartialLog);
            ShowPhotos(summary);
            _message.text = "";

            _inkLines.Clear();
            _inkLines.Add(_score);
            _matches.Clear();
            if (summary.Matches != null)
            {
                foreach (SeasonMatchEntry m in summary.Matches)
                {
                    _matches.Add(BuildRow(m, out VisualElement ink));
                    _inkLines.Add(ink);
                }
            }
            _inkLines.Add(_income);

            if (_timeSystem != null && !_timeSystem.Paused)
            {
                _timeSystem.Paused = true;
                _pausedByScreen = true;
            }
            IsOpen = true;
            SetButtonsEnabled(true);
            SetVisible(true);
            _reveal.Play(_inkLines, hasMatches ? _stamp : null, PlayStampSound);
            if (!hasMatches && _stamp != null)
            {
                _stamp.RemoveFromClassList(DocumentReveal.StampRaisedClass);
            }
            if (_keys != null)
            {
                _keys.Open(_panel);
            }
            if (_uiModalChannel != null)
            {
                _uiModalChannel.Raise(true);
            }
        }

        /// <summary>The pitch at the first and the last match, side by side (M.10d). One match so far shows one.</summary>
        private void ShowPhotos(in SeasonSummary summary)
        {
            ReleasePhotos();
            bool two = !summary.FirstPhoto.IsEmpty && summary.FirstPhoto.Day != summary.LastPhoto.Day;
            bool any = ShowPhoto("photo-last", !summary.LastPhoto.IsEmpty, false, summary.LastPhoto, summary);
            ShowPhoto("photo-first", any && two, true, summary.FirstPhoto, summary);
            SetShown(_photos, any);
            _scroll?.EnableInClassList("season-scroll--short", any);
        }

        private bool ShowPhoto(string card, bool wanted, bool first, in SeasonPhoto photo, in SeasonSummary summary)
        {
            VisualElement element = _photos?.Q<VisualElement>(card);
            Texture2D picture = null;
            if (wanted && element != null)
            {
                picture = new Texture2D(2, 2, TextureFormat.RGB24, true) { hideFlags = HideFlags.DontSave };
                if (picture.LoadImage(photo.Jpg, true))
                {
                    _pictures.Add(picture);
                    element.Q<VisualElement>("picture").style.backgroundImage = picture;
                    element.Q<Label>("caption").text = SeasonCardText.PhotoCaption(first, photo, summary);
                }
                else
                {
                    Destroy(picture);
                    picture = null;
                }
            }
            SetShown(element, picture != null);
            return picture != null;
        }

        private void ReleasePhotos()
        {
            foreach (Texture2D picture in _pictures)
            {
                Destroy(picture);
            }
            _pictures.Clear();
        }

        private void OnDestroy() => ReleasePhotos();

        private void Continue()
        {
            if (!IsOpen || _saving)
            {
                return;
            }
            IsOpen = false;
            if (_keys != null)
            {
                _keys.Close(_panel);
            }
            _reveal?.Finish();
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

        private void PlayStampSound()
        {
            if (_sfx != null && _stampClip != null)
            {
                _sfx.PlayOneShot(_stampClip);
            }
        }

        /// <summary>Printed day + tier; score, grade and income in ink (<paramref name="ink"/>).</summary>
        private static VisualElement BuildRow(in SeasonMatchEntry m, out VisualElement ink)
        {
            var row = new VisualElement();
            row.AddToClassList("season-row");
            row.Add(Cell(SeasonCardText.MatchDay(m), "season-day"));
            row.Add(Cell(SeasonCardText.MatchTier(m), "season-tier"));

            ink = new VisualElement();
            ink.AddToClassList("row");
            ink.AddToClassList("grow");
            Label score = Cell(SeasonCardText.MatchScore(m), "season-score-cell");
            score.AddToClassList("ink");
            GradeStyle.Apply(score, m.Grade);
            ink.Add(score);
            Label grade = Cell(InspectionGradeText.ToLabel(m.Grade), "season-grade-cell");
            grade.AddToClassList("ink");
            GradeStyle.Apply(grade, m.Grade);
            var gradeBox = new VisualElement();
            gradeBox.AddToClassList("season-grade-box");
            bool loop = GradeStyle.ClassFor(m.Grade) == GradeStyle.Bad;
            gradeBox.Add(loop ? InkCircle.Around(grade) : grade);
            ink.Add(gradeBox);
            Label income = Cell(SeasonCardText.MatchIncome(m), "season-income-cell");
            income.AddToClassList("ink");
            ink.Add(income);
            DocumentReveal.AddCover(ink);
            row.Add(ink);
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
