using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine.UIElements;

namespace Greenkeeper.UI
{
    /// <summary>
    /// M.9-UI document entrance (ART_DIRECTION §7.1), USS transitions only:
    /// 1) the sheet slides up from below (.doc-sheet--away removed),
    /// 2) ink lines are written one by one, 0.15 s apart (a paper-coloured
    ///    .ink-cover over each value is pulled right → left). The cover is
    ///    open by default and closed only while the entrance runs, so the
    ///    values stay readable even if the animation never runs,
    /// 3) the stamp lands (.stamp--raised removed: big → small with a short
    ///    turn and an ease-out-back bounce), the board jolts, the SFX hook runs.
    /// Timing runs on the panel scheduler (real time, not Time.timeScale).
    /// <see cref="Finish"/> jumps to the end state (first Enter during the
    /// animation); <see cref="IsPlaying"/> tells the screens which Enter it is.
    /// </summary>
    public sealed class DocumentReveal
    {
        public const string NoAnimClass = "no-anim";
        public const string SheetAwayClass = "doc-sheet--away";
        public const string InkCoverClass = "ink-cover";
        public const string CoverClosedClass = "ink-cover--closed";
        public const string WrittenClass = "ink-line--written";
        public const string StampRaisedClass = "stamp--raised";
        public const string JoltClass = "clipboard--jolt";

        public const long SlideMs = 450;
        public const long LineStepMs = 150;
        public const long StampDelayMs = 180;
        public const long StampLandMs = 220;
        public const long JoltMs = 80;

        private readonly VisualElement _root;
        private readonly VisualElement _sheet;
        private readonly VisualElement _board;
        private readonly List<IVisualElementScheduledItem> _scheduled = new List<IVisualElementScheduledItem>();
        private readonly List<VisualElement> _lines = new List<VisualElement>();
        private VisualElement _stamp;
        private Action _onStamp;
        private bool _stampFired;

        // Cover of a text value (a sibling, see AddCover).
        private static readonly ConditionalWeakTable<VisualElement, VisualElement> s_SiblingCovers =
            new ConditionalWeakTable<VisualElement, VisualElement>();

        public bool IsPlaying { get; private set; }

        /// <param name="root">Element whose subtree animates (gets .no-anim while snapping).</param>
        /// <param name="sheet">Slides in (.doc-sheet).</param>
        /// <param name="board">Jolts when the stamp lands (.clipboard); may be null.</param>
        public DocumentReveal(VisualElement root, VisualElement sheet, VisualElement board)
        {
            _root = root;
            _sheet = sheet;
            _board = board;
            if (sheet != null)
            {
                ScreenFit.Keep(sheet, root, 40f);
                VisualElement buttons = root.Q<VisualElement>("buttons");
                if (buttons != null)
                {
                    ScreenFit.PlaceBeside(sheet, root, buttons);
                }
            }
        }

        /// <summary>
        /// Adds the write-in cover to a value element (once). A container gets
        /// the cover as a child. A Label / TextElement must stay a layout leaf
        /// — with a child its text is no longer measured and the label
        /// collapses to its padding (M.9-UI bug) — so its cover is an absolute
        /// sibling that follows the label's box.
        /// </summary>
        public static void AddCover(VisualElement line)
        {
            if (line == null || CoverOf(line) != null)
            {
                return;
            }
            var cover = new VisualElement { pickingMode = PickingMode.Ignore };
            cover.AddToClassList(InkCoverClass);
            if (!(line is TextElement))
            {
                line.Add(cover);
                return;
            }
            VisualElement parent = line.hierarchy.parent;
            if (parent == null)
            {
                return;
            }
            cover.style.position = Position.Absolute;
            cover.style.right = StyleKeyword.Auto;
            cover.style.bottom = StyleKeyword.Auto;
            parent.hierarchy.Insert(parent.hierarchy.IndexOf(line) + 1, cover);
            s_SiblingCovers.Add(line, cover);
            line.RegisterCallback<GeometryChangedEvent>(_ => FitCover(line, cover));
            FitCover(line, cover);
        }

        /// <summary>The value's cover, or null.</summary>
        public static VisualElement CoverOf(VisualElement line)
        {
            if (line == null)
            {
                return null;
            }
            if (s_SiblingCovers.TryGetValue(line, out VisualElement sibling))
            {
                return sibling;
            }
            foreach (VisualElement child in line.hierarchy.Children())
            {
                if (child.ClassListContains(InkCoverClass))
                {
                    return child;
                }
            }
            return null;
        }

        private static void FitCover(VisualElement line, VisualElement cover)
        {
            UnityEngine.Rect r = line.layout;
            cover.style.left = r.x - 4f;
            cover.style.top = r.y - 2f;
            cover.style.width = r.width + 8f;
            cover.style.height = r.height + 4f;
        }

        /// <summary>
        /// Starts the entrance. <paramref name="lines"/> are written in order;
        /// each one should already carry a cover (<see cref="AddCover"/>).
        /// </summary>
        public void Play(IEnumerable<VisualElement> lines, VisualElement stamp, Action onStamp)
        {
            StopScheduled();
            _lines.Clear();
            if (lines != null)
            {
                _lines.AddRange(lines);
            }
            _stamp = stamp;
            _onStamp = onStamp;
            _stampFired = false;
            IsPlaying = true;

            // Snap to the start state without transitions, then let them run.
            _root.AddToClassList(NoAnimClass);
            _sheet?.AddToClassList(SheetAwayClass);
            foreach (VisualElement line in _lines)
            {
                SetWritten(line, false);
            }
            _stamp?.AddToClassList(StampRaisedClass);
            _board?.RemoveFromClassList(JoltClass);

            long t = 30;
            At(t, () => _root.RemoveFromClassList(NoAnimClass));
            t += 30;
            At(t, () => _sheet?.RemoveFromClassList(SheetAwayClass));
            t += SlideMs - 100; // the first line starts as the sheet settles
            foreach (VisualElement line in _lines)
            {
                VisualElement l = line;
                At(t, () => SetWritten(l, true));
                t += LineStepMs;
            }
            if (_stamp != null)
            {
                t += StampDelayMs;
                At(t, () => _stamp.RemoveFromClassList(StampRaisedClass));
                t += StampLandMs;
                At(t, () =>
                {
                    FireStamp();
                    _board?.AddToClassList(JoltClass);
                });
                t += JoltMs;
                At(t, () => _board?.RemoveFromClassList(JoltClass));
            }
            At(t + 10, () => IsPlaying = false);
        }

        /// <summary>Jumps to the end state: everything written, stamp down.</summary>
        public void Finish()
        {
            if (!IsPlaying)
            {
                return;
            }
            SnapToEnd(fireStamp: true);
        }

        /// <summary>
        /// Stops the entrance (screen hidden) and leaves the end state, so a
        /// later show never starts from a half-written form.
        /// </summary>
        public void Cancel()
        {
            if (!IsPlaying)
            {
                return;
            }
            SnapToEnd(fireStamp: false);
        }

        private void SnapToEnd(bool fireStamp)
        {
            StopScheduled();
            _root.AddToClassList(NoAnimClass);
            _sheet?.RemoveFromClassList(SheetAwayClass);
            foreach (VisualElement line in _lines)
            {
                SetWritten(line, true);
            }
            _stamp?.RemoveFromClassList(StampRaisedClass);
            _board?.RemoveFromClassList(JoltClass);
            if (fireStamp)
            {
                FireStamp();
            }
            // Leave .no-anim on for a moment so the snap itself does not animate.
            At(60, () => _root.RemoveFromClassList(NoAnimClass));
        }

        private void StopScheduled()
        {
            foreach (IVisualElementScheduledItem item in _scheduled)
            {
                item.Pause();
            }
            _scheduled.Clear();
            IsPlaying = false;
        }

        private static void SetWritten(VisualElement line, bool written)
        {
            line.EnableInClassList(WrittenClass, written);
            CoverOf(line)?.EnableInClassList(CoverClosedClass, !written);
        }

        private void FireStamp()
        {
            if (_stampFired || _stamp == null)
            {
                return;
            }
            _stampFired = true;
            _onStamp?.Invoke();
        }

        private void At(long ms, Action action)
        {
            _scheduled.Add(_root.schedule.Execute(action).StartingIn(ms));
        }
    }
}
