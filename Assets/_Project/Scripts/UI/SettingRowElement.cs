using System;
using Greenkeeper.Core;
using UnityEngine.UIElements;

namespace Greenkeeper.UI
{
    /// <summary>
    /// One settings line as a scoreboard strip (M.10c). Shows the row's state
    /// and turns clicks into "step to index"; keys are handled by
    /// <see cref="SettingsPanelController"/>.
    /// </summary>
    public sealed class SettingRowElement : VisualElement
    {
        private readonly Label _value;
        private readonly StepBar _bar;
        private readonly VisualElement _previous;
        private readonly VisualElement _next;
        private readonly Label[] _states;
        private int _index;
        private int _count;

        public SettingRow Row { get; }

        /// <summary>The player picked this step with the pointer.</summary>
        public event Action<SettingRowElement, int> Picked;

        public SettingRowElement(SettingRow row)
        {
            Row = row;
            name = row.Id;
            focusable = true;
            AddToClassList("setting");
            Add(new SlantBlock { Side = SlantBlock.SlantSide.Both, pickingMode = PickingMode.Ignore });
            this[0].AddToClassList("setting__mark");
            Add(Text(row.Label, "setting__label"));

            var control = new VisualElement { name = "control" };
            control.AddToClassList("setting__control");
            Add(control);
            switch (row.Kind)
            {
                case SettingKind.Choice:
                    _previous = Arrow(false);
                    _next = Arrow(true);
                    _value = Text("", "setting__choice");
                    control.Add(_previous);
                    control.Add(_value);
                    control.Add(_next);
                    break;
                case SettingKind.Bar:
                    _bar = new StepBar();
                    _bar.AddToClassList("setting__bar");
                    _value = Text("", "setting__number");
                    control.Add(_bar);
                    control.Add(_value);
                    RegisterDrag();
                    break;
                case SettingKind.Switch:
                    _states = new[] { Text("KAPALI", "setting__state"), Text("AÇIK", "setting__state") };
                    for (int i = 0; i < _states.Length; i++)
                    {
                        int step = i;
                        _states[i].pickingMode = PickingMode.Position;
                        _states[i].RegisterCallback<ClickEvent>(_ => Pick(step));
                        control.Add(_states[i]);
                    }
                    break;
                default:
                    AddToClassList("setting--key");
                    _value = Text("", "setting__key");
                    control.Add(_value);
                    break;
            }
            RegisterCallback<PointerEnterEvent>(_ => Focus()); // the explanation follows the pointer
        }

        public void Refresh(SettingsContext context, in GameSettings settings)
        {
            _count = Row.Count(context, settings);
            _index = Row.Index(context, settings);
            EnableInClassList("setting--off", !Row.Enabled(settings));
            if (_value != null)
            {
                _value.text = _index >= 0 ? Row.Text(context, settings, _index) : "";
            }
            _bar?.Set(_index, _count - 1);
            _previous?.EnableInClassList("setting__arrow--end", _index <= 0);
            _next?.EnableInClassList("setting__arrow--end", _index >= _count - 1);
            for (int i = 0; _states != null && i < _states.Length; i++)
            {
                _states[i].EnableInClassList("setting__state--on", i == _index);
            }
        }

        private void Pick(int index)
        {
            if (index >= 0 && index < _count && index != _index)
            {
                Picked?.Invoke(this, index);
            }
        }

        private VisualElement Arrow(bool right)
        {
            var glyph = new ArrowGlyph(right) { name = right ? "next" : "previous" };
            glyph.AddToClassList("setting__arrow");
            glyph.RegisterCallback<ClickEvent>(_ => Pick(_index + (right ? 1 : -1)));
            return glyph;
        }

        private void RegisterDrag()
        {
            _bar.RegisterCallback<PointerDownEvent>(evt =>
            {
                _bar.CapturePointer(evt.pointerId);
                Pick(_bar.FilledAt(evt.localPosition.x));
            });
            _bar.RegisterCallback<PointerMoveEvent>(evt =>
            {
                if (_bar.HasPointerCapture(evt.pointerId))
                {
                    Pick(_bar.FilledAt(evt.localPosition.x));
                }
            });
            _bar.RegisterCallback<PointerUpEvent>(evt => _bar.ReleasePointer(evt.pointerId));
        }

        private static Label Text(string text, string className)
        {
            var label = new Label(text) { pickingMode = PickingMode.Ignore };
            label.AddToClassList(className);
            return label;
        }
    }
}
