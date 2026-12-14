using Greenkeeper.Core;
using Greenkeeper.Core.Events;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Greenkeeper.UI
{
    /// <summary>
    /// Report card screen (M.4, GDD §6.2 — the game's signature UI), UI
    /// Toolkit. Listens on OnInspectionCompleted, shows item scores, letter
    /// grades, the weighted total and the inspector's one-line comment, and
    /// stays open (modal) until "Devam" or Enter. Announces open/close on
    /// OnUiModalChanged so player input is suspended and the morning summary
    /// waits behind the card. Grade colours follow ART_DIRECTION §7's status
    /// scale (USS classes grade--good / --warn / --bad).
    /// </summary>
    public sealed class ReportCardScreen : MonoBehaviour
    {
        [SerializeField] private UIDocument _document;
        [SerializeField] private GradeEventChannelSO _reportChannel;
        [SerializeField] private BoolEventChannelSO _uiModalChannel;

        private VisualElement _root;
        private Label _title;
        private Label _subtitle;
        private VisualElement _itemList;
        private Label _totalGrade;
        private Label _totalScore;
        private Label _feedback;
        private Button _continue;
        private int _shownFrame = -1;

        public bool IsOpen { get; private set; }

        private void OnEnable()
        {
            if (_reportChannel != null)
            {
                _reportChannel.Subscribe(Show);
            }
        }

        private void OnDisable()
        {
            if (_reportChannel != null)
            {
                _reportChannel.Unsubscribe(Show);
            }
            if (_continue != null)
            {
                _continue.clicked -= Close;
            }
            _root = null;
        }

        private void Start()
        {
            // UIDocument builds its tree in its own OnEnable; bind after that.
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
            VisualElement root = _document.rootVisualElement.Q<VisualElement>("report-card-root");
            if (root == null)
            {
                return false;
            }
            _root = root;
            _title = root.Q<Label>("title");
            _subtitle = root.Q<Label>("subtitle");
            _itemList = root.Q<VisualElement>("items");
            _totalGrade = root.Q<Label>("total-grade");
            _totalScore = root.Q<Label>("total-score");
            _feedback = root.Q<Label>("feedback");
            _continue = root.Q<Button>("continue");
            if (_continue != null)
            {
                _continue.clicked += Close;
            }
            return true;
        }

        private void Show(InspectionReport report)
        {
            if (!Bind())
            {
                Debug.LogWarning("[ReportCard] UI document not ready; report card skipped.");
                return;
            }

            _title.text = "DENETİM KARNESİ";
            _subtitle.text = $"{report.LeagueName} · Kademe {report.Tier} · Gün {report.Day}";

            _itemList.Clear();
            if (report.Items != null)
            {
                foreach (InspectionItemResult item in report.Items)
                {
                    _itemList.Add(BuildRow(item));
                }
            }

            _totalGrade.text = InspectionGradeText.ToLabel(report.Grade);
            SetGradeClass(_totalGrade, report.Grade);
            _totalScore.text = $"{report.TotalScore:0} / 100";
            _feedback.text = string.IsNullOrEmpty(report.FeedbackLine) ? "" : $"“{report.FeedbackLine}”";

            _shownFrame = Time.frameCount;
            SetVisible(true);
            IsOpen = true;
            if (_uiModalChannel != null)
            {
                _uiModalChannel.Raise(true);
            }
        }

        private void Update()
        {
            if (!IsOpen || Time.frameCount == _shownFrame)
            {
                return;
            }
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null &&
                (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame))
            {
                Close();
            }
        }

        private void Close()
        {
            if (!IsOpen)
            {
                return;
            }
            IsOpen = false;
            SetVisible(false);
            if (_uiModalChannel != null)
            {
                _uiModalChannel.Raise(false);
            }
        }

        private static VisualElement BuildRow(in InspectionItemResult item)
        {
            var row = new VisualElement();
            row.AddToClassList("item-row");

            var name = new Label(item.DisplayName);
            name.AddToClassList("item-name");
            row.Add(name);

            var barTrack = new VisualElement();
            barTrack.AddToClassList("item-bar");
            var barFill = new VisualElement();
            barFill.AddToClassList("item-bar-fill");
            barFill.style.width = Length.Percent(Mathf.Clamp(item.Score, 0f, 100f));
            SetGradeClass(barFill, item.Grade);
            barTrack.Add(barFill);
            row.Add(barTrack);

            var score = new Label($"{item.Score:0}");
            score.AddToClassList("item-score");
            row.Add(score);

            var grade = new Label(InspectionGradeText.ToLabel(item.Grade));
            grade.AddToClassList("item-grade");
            SetGradeClass(grade, item.Grade);
            row.Add(grade);

            return row;
        }

        /// <summary>ART_DIRECTION §7 status scale: A+/A/B good, C/D warning, F bad.</summary>
        private static void SetGradeClass(VisualElement element, InspectionGrade grade)
        {
            element.RemoveFromClassList("grade--good");
            element.RemoveFromClassList("grade--warn");
            element.RemoveFromClassList("grade--bad");
            string cls = grade <= InspectionGrade.B ? "grade--good"
                : grade <= InspectionGrade.D ? "grade--warn"
                : "grade--bad";
            element.AddToClassList(cls);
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
