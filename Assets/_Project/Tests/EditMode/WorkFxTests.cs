using Greenkeeper.EditorTools;
using Greenkeeper.Gameplay;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Greenkeeper.Tests
{
    /// <summary>M.10b work effects: load signal, assets, option defaults.</summary>
    public class WorkFxTests
    {
        /// <summary>One cell of clippings every 0.1 s, the way the grid is cut.</summary>
        private static float Run(float fps, float litresPerSecond, float seconds, CutLoadMeter meter, ref float basket)
        {
            float dt = 1f / fps;
            float nextCell = 0.1f;
            for (float t = 0f; t < seconds; t += dt)
            {
                if (t >= nextCell)
                {
                    basket += litresPerSecond * 0.1f;
                    nextCell += 0.1f;
                }
                meter.Tick(basket, true, dt, 0.9f);
            }
            return meter.Load01;
        }

        [Test]
        public void Load_FollowsTheGrassCut_AtAnyFrameRate()
        {
            foreach (float fps in new[] { 30f, 60f, 200f })
            {
                float basket = 5f;
                Assert.That(Run(fps, 0.9f, 2f, new CutLoadMeter(), ref basket), Is.InRange(0.75f, 1f), fps + " fps, tall");
                basket = 5f;
                Assert.That(Run(fps, 0.3f, 2f, new CutLoadMeter(), ref basket), Is.InRange(0.2f, 0.45f), fps + " fps, short");
            }
        }

        [Test]
        public void Load_IsZero_OnMownGrass_WhenIdle_AndWhenTheBasketIsEmptied()
        {
            var meter = new CutLoadMeter();
            float basket = 40f;
            Assert.That(Run(60f, 0f, 1f, meter, ref basket), Is.EqualTo(0f), "mown grass, first tick included");
            Run(60f, 0.9f, 1f, meter, ref basket);
            Assert.That(meter.Tick(basket, false, 0.016f, 0.9f), Is.EqualTo(0f), "trigger released");
            Assert.That(meter.Tick(0f, true, 0.016f, 0.9f), Is.EqualTo(0f), "emptied basket");
            basket = 0f;
            Run(60f, 0f, 2f, meter, ref basket);
            Assert.That(meter.Load01, Is.LessThan(0.01f), "mowing on with nothing to cut");
        }

        [Test]
        public void Assets_Exist_AndTheWaterMaterialIsTransparent()
        {
            var settings = AssetDatabase.LoadAssetAtPath<WorkFxSettingsSO>(StadiumSceneBuilder.WorkFxSettingsPath);
            Assert.IsNotNull(settings);
            Assert.That(settings.clippingLengthM.x, Is.GreaterThan(settings.clippingWidthM * 3f), "cut leaves, not confetti");
            Mesh leaf = WorkFx.BuildLeafMesh();
            Assert.That(leaf.GetVertexAttributeFormat(UnityEngine.Rendering.VertexAttribute.Color),
                Is.EqualTo(UnityEngine.Rendering.VertexAttributeFormat.UNorm8), "particle meshes misread float colours");
            Object.DestroyImmediate(leaf);
            var water = AssetDatabase.LoadAssetAtPath<Material>(StadiumSceneBuilder.WaterFxMaterialPath);
            Assert.IsNotNull(water, "run the scene builder");
            Assert.IsTrue(water.IsKeywordEnabled("_SURFACE_TYPE_TRANSPARENT"));
            Assert.That(water.renderQueue, Is.GreaterThanOrEqualTo(3000));
        }

        [Test]
        public void Options_StartWithEverythingOn()
        {
            VisualOptions o = VisualOptions.Default;
            Assert.That((o.Wind, o.WorkEffects, o.WorkSounds), Is.EqualTo((1f, 1f, 1f)));
        }
    }
}
