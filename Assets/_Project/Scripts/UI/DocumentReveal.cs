using System;
using System.Collections.Generic;
using UnityEngine.UIElements;

namespace Greenkeeper.UI
{
    /// <summary>
    /// M.9-UI document entrance (ART_DIRECTION §7.1), USS transitions only:
    /// 1) the sheet slides up from below (.doc-sheet--away removed),
    /// 2) ink lines are written one by one, 0.15 s apart (a paper-coloured
    ///    .ink-cover over each value is pulled right → left),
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

        public bool IsPlaying { get; private set; }

        /// <param name="root">Element whose subtree animates (gets .no-anim while snapping).</param>
        /// <param name="sheet">Slides in (.doc-sheet).</param>
        /// <param name="board">Jolts when the stamp lands (.clipboard); may be null.</param>
        public DocumentReveal(VisualElement root, VisualElement sheet, VisualElement board)
        {
            _root = root;
            _sheet = sheet;
            _board = board;
        }

        /// <summary>Adds the write-in cover to a value element (once).</summary>
        public static void AddCover(VisualElement line)
        {
            if (line == null || line.Q(className: InkCoverClass) != null)
            {
                return;
            }
            var cover = new VisualElement { pickingMode = PickingMode.Ignore };
            cover.AddToClassList(InkCoverClass);
            line.Add(cover);
        }

        /// <summary>
        /// Starts the entrance. <paramref name="lines"/> are written in order;
        /// each one should already carry a cover (<see cref="AddCover"/>).
        /// </summary>
        public void Play(IEnumerable<VisualElement> lines, VisualElement stamp, Action onStamp)
        {
            Cancel();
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
                line.RemoveFromClassList(WrittenClass);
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
                At(t, () => l.AddToClassList(WrittenClass));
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
            Cancel();
            _root.AddToClassList(NoAnimClass);
            _sheet?.RemoveFromClassList(SheetAwayClass);
            foreach (VisualElement line in _lines)
            {
                line.AddToClassList(WrittenClass);
            }
            _stamp?.RemoveFromClassList(StampRaisedClass);
            _board?.RemoveFromClassList(JoltClass);
            FireStamp();
            IsPlaying = false;
            // Leave .no-anim on for a moment so the snap itself does not animate.
            At(60, () => _root.RemoveFromClassList(NoAnimClass));
        }

        /// <summary>Stops scheduled steps without changing classes (screen hidden).</summary>
        public void Cancel()
        {
            foreach (IVisualElementScheduledItem item in _scheduled)
            {
                item.Pause();
            }
            _scheduled.Clear();
            IsPlaying = false;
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
