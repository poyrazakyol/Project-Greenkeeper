using Greenkeeper.Core;
using Greenkeeper.Gameplay;
using Greenkeeper.Pitch;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Greenkeeper.Debugging
{
    /// <summary>
    /// M.10a debug view [F7]: time of day, stadium tier set and the visual
    /// options. While open: PageUp/PageDown moves the light through the day
    /// (the game clock is untouched), End returns to the clock, Home switches
    /// the tier set, numpad 1-8 the options. M.10d: numpad 9 picks today's
    /// weather, numpad 0 today's event (debug only, tomorrow stays as drawn).
    /// </summary>
    public sealed class LookDebugPanel : MonoBehaviour
    {
        private static readonly float[] DensitySteps = { 1f, 0.5f, 0f };

        [SerializeField] private LookController _look;
        [SerializeField] private StadiumEnvironment _environment;
        [SerializeField] private DayPlanController _dayPlans;
        [SerializeField] private PitchController _pitch;

        private bool _visible;

        private void Update()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null)
            {
                return;
            }
            if (keyboard.f7Key.wasPressedThisFrame)
            {
                _visible = !_visible;
            }
            if (!_visible)
            {
                return;
            }
            if (keyboard.homeKey.wasPressedThisFrame)
            {
                _environment.SetTier(_environment.CurrentTier == 1 ? 2 : 1);
            }
            int step = (keyboard.pageUpKey.isPressed ? 1 : 0) - (keyboard.pageDownKey.isPressed ? 1 : 0);
            if (step != 0)
            {
                _look.TimeOverride01 = Mathf.Clamp01((_look.TimeOverride01 ?? _look.Time01) + step * 0.15f * Time.unscaledDeltaTime);
            }
            if (keyboard.endKey.wasPressedThisFrame)
            {
                _look.TimeOverride01 = null;
            }
            if (_dayPlans != null && keyboard.numpad9Key.wasPressedThisFrame)
            {
                _dayPlans.DebugSetWeather((WeatherKind)(((int)_dayPlans.Today.Weather + 1) % 4));
            }
            if (_dayPlans != null && keyboard.numpad0Key.wasPressedThisFrame)
            {
                _dayPlans.DebugSetEvent((DayEventKind)(((int)_dayPlans.Today.Event + 1) % 4));
            }
            UpdateOptions(keyboard);
        }

        private void UpdateOptions(Keyboard keyboard)
        {
            VisualOptions options = _look.Options;
            bool changed = true;
            if (keyboard.numpad1Key.wasPressedThisFrame)
            {
                options.Shadows = (ShadowQualityLevel)(((int)options.Shadows + 1) % 4);
            }
            else if (keyboard.numpad2Key.wasPressedThisFrame)
            {
                int i = System.Array.IndexOf(DensitySteps, options.GrassDensity);
                options.GrassDensity = DensitySteps[(i + 1) % DensitySteps.Length];
            }
            else if (keyboard.numpad3Key.wasPressedThisFrame)
            {
                options.AmbientOcclusion = !options.AmbientOcclusion;
            }
            else if (keyboard.numpad4Key.wasPressedThisFrame)
            {
                options.Bloom = !options.Bloom;
            }
            else if (keyboard.numpad5Key.wasPressedThisFrame)
            {
                options.Vignette = !options.Vignette;
            }
            else if (keyboard.numpad6Key.wasPressedThisFrame)
            {
                options.Wind = NextAmount(options.Wind);
            }
            else if (keyboard.numpad7Key.wasPressedThisFrame)
            {
                options.WorkEffects = NextAmount(options.WorkEffects);
            }
            else if (keyboard.numpad8Key.wasPressedThisFrame)
            {
                options.WorkSounds = NextAmount(options.WorkSounds);
            }
            else
            {
                changed = false;
            }
            if (changed)
            {
                _look.ApplyOptions(options);
            }
        }

        private static float NextAmount(float value) => value > 0.75f ? 0.5f : value > 0.25f ? 0f : 1f;

        private void OnGUI()
        {
            if (!_visible || DebugHudVisibility.Hidden)
            {
                return;
            }
            VisualOptions o = _look.Options;
            string held = _look.TimeOverride01.HasValue ? "  (sabit, End = saate dön)" : "";
            GUI.Box(new Rect(8f, 40f, 470f, 144f), GUIContent.none);
            GUI.Label(new Rect(14f, 44f, 460f, 20f), $"Işık saati [F7]: {_look.Time01:0.00}{held}  [PgUp/PgDn]");
            GUI.Label(new Rect(14f, 64f, 460f, 20f), $"Çevre seti: K{_environment.CurrentTier}  [Home]");
            GUI.Label(new Rect(14f, 84f, 460f, 56f),
                $"Num1 gölge {o.Shadows} · Num2 çim x{o.GrassDensity:0.0} · Num3 SSAO {OnOff(o.AmbientOcclusion)} · " +
                $"Num4 bloom {OnOff(o.Bloom)} · Num5 vignette {OnOff(o.Vignette)} · " +
                $"Num6 rüzgâr x{o.Wind:0.0} · Num7 iş efekti x{o.WorkEffects:0.0} · Num8 iş sesi x{o.WorkSounds:0.0}");
            if (_dayPlans != null)
            {
                DayConditions c = _dayPlans.Conditions;
                string rain = c.Today.Weather == WeatherKind.Rain ? $" (yağan %{_pitch.RainFallen01 * 100f:0})" : "";
                GUI.Label(new Rect(14f, 142f, 460f, 40f),
                    $"Num9 hava: {c.Today.Weather}{rain} · Num0 olay: {c.Today.Event} · yığın {_dayPlans.MoleHeaps.Count}\n" +
                    $"Yarın: {c.Tomorrow.Weather} / {c.Tomorrow.Event} · tohum {_dayPlans.CareerSeed}");
            }
        }

        private static string OnOff(bool on) => on ? "açık" : "kapalı";
    }
}
