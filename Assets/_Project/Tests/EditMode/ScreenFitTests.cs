using Greenkeeper.EditorTools;
using Greenkeeper.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Greenkeeper.Tests
{
    /// <summary>M.10c: panels fit every screen shape and the largest interface size.</summary>
    public class ScreenFitTests
    {
        [Test]
        public void PanelShrinksOnlyWhenTooTall()
        {
            Assert.That(ScreenFit.ScaleFor(900f, 1040f), Is.EqualTo(1f));
            Assert.That(ScreenFit.ScaleFor(1000f, 800f), Is.EqualTo(0.8f).Within(1e-5f));
            Assert.That(ScreenFit.ScaleFor(float.NaN, float.NaN), Is.EqualTo(1f), "not laid out yet");
        }

        [Test]
        public void RoundingSteps_DoNotMoveThePaperAgain()
        {
            Assert.That(ScreenFit.Settled(float.NaN, 0f), Is.False, "first layout always applies");
            Assert.That(ScreenFit.Settled(120f, 121f), Is.True, "one unit of rounding");
            Assert.That(ScreenFit.Settled(120f, 122f), Is.False, "a real change");
        }

        [Test]
        public void Buttons_StandBesideTheDocument_OnEveryScreenWidth()
        {
            foreach (float screen in new[] { 1536f, 1920f, 2048f, 2580f }) // 1536: the 16:9 screen at 125 % UI size
            {
                foreach ((float width, float button) in new[] { (1000f, 330f), (880f, 330f), (860f, 330f), (1000f, 400f) })
                {
                    (float shift, float right) = ScreenFit.Beside(width, button, screen);
                    float left = (screen - width) * 0.5f - shift;
                    float gap = screen - right - button - (left + width);
                    Assert.That(left, Is.GreaterThanOrEqualTo(32f - 0.01f), $"{width} on {screen}: left edge");
                    Assert.That(right, Is.GreaterThanOrEqualTo(32f - 0.01f), $"{width} on {screen}: right edge");
                    Assert.That(gap, Is.EqualTo(28f).Within(0.01f), $"{width} on {screen}: beside the paper");
                }
            }
            Assert.That(ScreenFit.Beside(1000f, 330f, 1920f).shift, Is.EqualTo(0f), "1080p: the paper stays in the middle");
            (float most, float edge) = ScreenFit.Beside(1400f, 330f, 1536f);
            Assert.That(most, Is.EqualTo(36f).Within(0.01f), "too wide: never off the screen");
            Assert.That(edge, Is.EqualTo(32f));
        }

        [Test]
        public void Panels_HaveAtLeast1920x1080UnitsOnEveryScreenShape()
        {
            var panel = AssetDatabase.LoadAssetAtPath<PanelSettings>("Assets/_Project/UI/UI_PanelSettings.asset");
            Assert.That(panel.screenMatchMode, Is.EqualTo(PanelScreenMatchMode.Expand));
            Assert.That(panel.referenceResolution, Is.EqualTo(new Vector2Int(1920, 1080)));
        }
    }
}
