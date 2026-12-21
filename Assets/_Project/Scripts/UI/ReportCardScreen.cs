using System.Collections.Generic;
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
    /// M.5a: on a match day the card is the pre-match inspection ("MAÇ
    /// ÖNCESİ DENETİM", orange MAÇ GÜNÜ badge, accent frame); on other days
    /// a daily review with the days left to the next match.
    /// M.5b: income row (base fee × grade multiplier, filled from
    /// OnEconomyChanged raised in the same day-end pass) and the promotion
    /// streak; "Dükkân [B]" hands the card's modal over to the shop, so the
    /// morning summary waits until the shop closes.
    /// M.9-UI: the card is an inspection form clipped to a board
    /// (ART_DIRECTION §7.1): fields, handwritten scores, the inspector's
    /// note and signature, and the total as a red stamp. It slides in, the
    /// scores are written line by line and the stamp lands (DocumentReveal;
    /// optional stamp SFX). Enter during the animation finishes it; the next
    /// Enter closes the card. Button clicks act at once.
    /// </summary>
    public sealed class ReportCardScreen : MonoBehaviour
    {
        [SerializeField] private UIDocument _document;
        [SerializeField] private GradeEventChannelSO _reportChannel;
        [SerializeField] private BoolEventChannelSO _uiModalChannel;
        [Tooltip("M.5b: income and promotion rows. Optional.")]
        [SerializeField] private EconomyEventChannelSO _economyChannel;
        [Tooltip("M.5b: the card's shop button opens this screen (same UI subsystem).")]
        [SerializeField] private ShopScreen _shop;
        [Tooltip("M.9-UI: played when the stamp lands. Empty = silent.")]
        [SerializeField] private AudioClip _stampClip;
        [SerializeField] private AudioSource _sfx;

        private VisualElement _root;
        private Label _title;
        private Label _matchBadge;
        private Label _club;
        private Label _league;
        private Label _date;
        private Label _nextMatch;
        private VisualElement _itemList;
        private Label _totalGrade;
        private Label _totalScore;
        private Label _feedback;
        private Button _continue;
        private Button _shopButton;
        private VisualElement _economyBlock;
        private Label _income;
        private Label _incomeDetail;
        private Label _promotion;
        private StampElement _stamp;
        private DocumentReveal _reveal;
        private readonly List<VisualElement> _inkLines = new List<VisualElement>();
        private InspectionReport _report;
        private EconomyDelta _economy;
        private bool _hasEconomy;
        private int _shownFrame = -1;

        public bool IsOpen { get; private set; }
        /// <summary>True while the entrance animation runs (verification drivers).</summary>
        public bool IsAnimating => _reveal != null && _reveal.IsPlaying;

        private void OnEnable()
        {
            if (_reportChannel != null)
            {
                _reportChannel.Subscribe(Show);
            }
            if (_economyChannel != null)
            {
                _economyChannel.Subscribe(OnEconomyChanged);
            }
        }

        private void OnDisable()
        {
            if (_reportChannel != null)
            {
                _reportChannel.Unsubscribe(Show);
            }
            if (_economyChannel != null)
            {
                _economyChannel.Unsubscribe(OnEconomyChanged);
            }
            if (_shopButton != null)
            {
                _shopButton.clicked -= OpenShop;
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
            _matchBadge = root.Q<Label>("match-badge");
            _club = root.Q<Label>("club");
            _league = root.Q<Label>("league");
            _date = root.Q<Label>("date");
            _nextMatch = root.Q<Label>("next-match");
            _itemList = root.Q<VisualElement>("items");
            _totalGrade = root.Q<Label>("total-grade");
            _totalScore = root.Q<Label>("total-score");
            _feedback = root.Q<Label>("feedback");
            _economyBlock = root.Q<VisualElement>("economy");
            _income = root.Q<Label>("income");
            _incomeDetail = root.Q<Label>("income-detail");
            _promotion = root.Q<Label>("promotion");
            _stamp = root.Q<StampElement>("stamp");
            _reveal = new DocumentReveal(root, root.Q<VisualElement>("sheet"), root.Q<VisualElement>("board"));
            DocumentReveal.AddCover(_totalScore);
            DocumentReveal.AddCover(_feedback);
            DocumentReveal.AddCover(_income);
            _shopButton = root.Q<Button>("shop");
            if (_shopButton != null)
            {
                _shopButton.clicked += OpenShop;
                SetShown(_shopButton, _shop != null);
            }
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

            // M.5a: pre-match inspection vs. daily review (no income, M.5b).
            _title.text = ReportCardText.FormNumber(report);
            SetShown(_matchBadge, report.IsMatchDay);
            _club.text = string.IsNullOrEmpty(report.ClubName) ? "—" : report.ClubName;
            _league.text = ReportCardText.League(report);
            _date.text = ReportCardText.Date(report);
            _nextMatch.text = ReportCardText.NextMatch(report);

            _inkLines.Clear();
            _itemList.Clear();
            if (report.Items != null)
            {
                foreach (InspectionItemResult item in report.Items)
                {
                    VisualElement row = BuildRow(item, out VisualElement ink);
                    _itemList.Add(row);
                    _inkLines.Add(ink);
                }
            }

            _totalGrade.text = InspectionGradeText.ToLabel(report.Grade);
            _totalScore.text = StampText.Score(report.TotalScore);
            GradeStyle.Apply(_totalScore, report.Grade);
            _inkLines.Add(_totalScore);
            if (_stamp != null)
            {
                _stamp.TopText = StampText.For(report.Grade);
                _stamp.BottomText = StampText.Score(report.TotalScore);
            }
            _feedback.text = report.FeedbackLine ?? "";
            if (_feedback.text.Length > 0)
            {
                _inkLines.Add(_feedback);
            }
            _report = report;
            FillEconomy();
            if (_economyBlock != null && _economyBlock.style.display != DisplayStyle.None)
            {
                _inkLines.Add(_income);
            }

            _shownFrame = Time.frameCount;
            SetVisible(true);
            _reveal.Play(_inkLines, _stamp, PlayStampSound);
            IsOpen = true;
            if (_uiModalChannel != null)
            {
                _uiModalChannel.Raise(true);
            }
        }

        private void PlayStampSound()
        {
            if (_sfx != null && _stampClip != null)
            {
                _sfx.PlayOneShot(_stampClip);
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
                // M.9-UI: the first Enter during the entrance only finishes it.
                if (_reveal != null && _reveal.IsPlaying)
                {
                    _reveal.Finish();
                }
                else
                {
                    Close();
                }
            }
            else if (keyboard != null && keyboard.bKey.wasPressedThisFrame)
            {
                OpenShop();
            }
        }

        /// <summary>Hands the modal over to the shop: the card hides without releasing it.</summary>
        private void OpenShop()
        {
            if (!IsOpen || _shop == null)
            {
                return;
            }
            IsOpen = false;
            _reveal?.Finish();
            SetVisible(false);
            _shop.OpenFromReportCard();
        }

        private void OnEconomyChanged(EconomyDelta delta)
        {
            _economy = delta;
            _hasEconomy = true;
            if (IsOpen)
            {
                FillEconomy();
            }
        }

        /// <summary>
        /// Match day: big "+1.250 ₺" with "1.000 ₺ × 1,25 (A)" under it once
        /// the economy has settled this day; other days: no income. Promotion
        /// streak below (ReportCardText.Economy keeps the M.5b branches).
        /// </summary>
        private void FillEconomy()
        {
            if (_income == null)
            {
                return;
            }
            ReportCardText.EconomyLines lines = ReportCardText.Economy(_report, _hasEconomy, _economy);
            SetShown(_economyBlock, lines.Visible);
            _income.text = lines.Amount;
            _incomeDetail.text = lines.Detail;
            _promotion.text = lines.Promotion;
            _promotion.EnableInClassList("promotion--earned", lines.PromotionEarned);
            SetShown(_promotion, lines.Promotion.Length > 0);
        }

        private void Close()
        {
            if (!IsOpen)
            {
                return;
            }
            IsOpen = false;
            _reveal?.Finish();
            SetVisible(false);
            if (_uiModalChannel != null)
            {
                _uiModalChannel.Raise(false);
            }
        }

        private static void SetShown(VisualElement element, bool shown)
        {
            if (element != null)
            {
                element.style.display = shown ? DisplayStyle.Flex : DisplayStyle.None;
            }
        }

        /// <summary>
        /// Printed item name, handwritten score and grade (paper status
        /// colours; an F also gets the correction loop). <paramref name="ink"/>
        /// is the part written in during the entrance.
        /// </summary>
        private static VisualElement BuildRow(in InspectionItemResult item, out VisualElement ink)
        {
            var row = new VisualElement();
            row.AddToClassList("item-row");

            var name = new Label(item.DisplayName);
            name.AddToClassList("item-name");
            row.Add(name);

            ink = new VisualElement();
            ink.AddToClassList("row");
            var score = new Label($"{item.Score:0}");
            score.AddToClassList("ink");
            score.AddToClassList("item-score");
            SetGradeClass(score, item.Grade);
            ink.Add(score);

            var cell = new VisualElement();
            cell.AddToClassList("item-grade-cell");
            var grade = new Label(InspectionGradeText.ToLabel(item.Grade));
            grade.AddToClassList("ink");
            grade.AddToClassList("item-grade");
            SetGradeClass(grade, item.Grade);
            if (GradeStyle.ClassFor(item.Grade) == GradeStyle.Bad)
            {
                grade.Add(new InkCircle());
            }
            cell.Add(grade);
            ink.Add(cell);
            DocumentReveal.AddCover(ink);
            row.Add(ink);
            return row;
        }

        /// <summary>ART_DIRECTION §7 status scale (shared with the season card).</summary>
        private static void SetGradeClass(VisualElement element, InspectionGrade grade) => GradeStyle.Apply(element, grade);

        private void SetVisible(bool visible)
        {
            if (_root != null)
            {
                _root.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
            }
        }
    }
}
