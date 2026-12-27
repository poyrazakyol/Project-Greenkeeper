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
        public void DocumentMovesAwayFromItsButtons_ButNeverOffScreen()
        {
            Assert.That(ScreenFit.ShiftFor(1000f, 1920f, 1424f), Is.EqualTo(0f), "1080p, normal size: as designed");
            Assert.That(ScreenFit.ShiftFor(860f, 1536f, 1040f), Is.EqualTo(158f).Within(0.01f));
            Assert.That(ScreenFit.ShiftFor(1400f, 1536f, 1040f), Is.EqualTo(68f).Within(0.01f), "stops at the left edge");
            Assert.That(ScreenFit.ShiftFor(float.NaN, 1536f, 1040f), Is.EqualTo(0f));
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
