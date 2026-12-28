using System.Collections.Generic;
using Greenkeeper.Core;
using Greenkeeper.EditorTools;
using Greenkeeper.Gameplay;
using Greenkeeper.Pitch;
using Greenkeeper.Tools;
using Greenkeeper.UI;
using NUnit.Framework;
using Unity.Collections;
using UnityEditor;
using UnityEngine;

namespace Greenkeeper.Tests
{
    /// <summary>M.10d tools: sprinklers, the wide fork and the laser liner.</summary>
    public class SprinklerTests
    {
        private StadiumDefinitionSO _stadium;
        private PitchGrid _grid;
        private SprinklerDefinitionSO _pair;
        private SprinklerDefinitionSO _four;

        [SetUp]
        public void SetUp()
        {
            _stadium = AssetDatabase.LoadAssetAtPath<StadiumDefinitionSO>(StadiumSceneBuilder.StadiumDefinitionPath);
            _pair = AssetDatabase.LoadAssetAtPath<SprinklerDefinitionSO>(ProgressionAssetsBuilder.SprinklerPairPath);
            _four = AssetDatabase.LoadAssetAtPath<SprinklerDefinitionSO>(ProgressionAssetsBuilder.SprinklerFourPath);
            _grid = PitchGrid.CreateCentered(_stadium, Allocator.Persistent);
        }

        [TearDown]
        public void TearDown() => _grid.Dispose();

        /// <summary>Player at a spot, looking at the ground two metres ahead (+Z).</summary>
        private ToolContext At(float x, float z)
        {
            var player = new Vector3(x, 0f, z);
            Vector3 eye = player + Vector3.up * 1.65f;
            return new ToolContext(player, Vector3.forward, new Ray(eye, (player + Vector3.forward * 2f - eye).normalized), _grid, _ => { });
        }

        private int Moisture(float x, float z)
        {
            Assert.That(_grid.TryWorldToCell(new Vector3(x, 0f, z), out int cx, out int cy), Is.True);
            return _grid.Cells[_grid.IndexOf(cx, cy)].Moisture;
        }

        [Test]
        public void Placing_TakesOneHoldEach_AndNeverMoreThanOwned()
        {
            var tool = new SprinklerTool();
            tool.UpdateAim(At(0f, 0f));
            Assert.That(tool.InHand, Is.Zero, "nothing without a kit");
            Assert.That(tool.CanPlace, Is.False);

            tool.SetKit(_pair);
            tool.OnUseHeld(At(0f, 0f), _pair.handlingSeconds * 0.5f);
            Assert.That(tool.Handling01, Is.EqualTo(0.5f).Within(1e-3f));
            tool.OnUseHeld(At(0f, 0f), _pair.handlingSeconds * 0.6f);
            Assert.That(tool.Set.Placed.Count, Is.EqualTo(1));
            Assert.That(tool.Set.Placed[0].y, Is.EqualTo(2f).Within(0.01f), "at the aimed spot");
            tool.OnUseHeld(At(10f, 0f), 5f);
            Assert.That(tool.Set.Placed.Count, Is.EqualTo(1), "the next one needs a new press");

            tool.OnUseReleased(At(10f, 0f));
            tool.OnUseHeld(At(0f, 0f), 5f);
            Assert.That(tool.Set.Placed.Count, Is.EqualTo(1), "not on top of another");
            tool.OnUseHeld(At(10f, 0f), 5f);
            Assert.That(tool.InHand, Is.Zero);
            tool.OnUseReleased(At(20f, 0f));
            tool.OnUseHeld(At(20f, 0f), 5f);
            Assert.That(tool.Set.Placed.Count, Is.EqualTo(2));

            tool.SetKit(_four);
            Assert.That(tool.InHand, Is.EqualTo(2), "the bigger kit counts the ones already standing");
        }

        [Test]
        public void PickingUp_NeedsToStandBesideIt_AndTakesOnePerHold()
        {
            var tool = new SprinklerTool();
            tool.SetKit(_pair);
            tool.Set.Add(new Vector2(0f, 0f));
            tool.Set.Add(new Vector2(1.5f, 0f));
            tool.TickPickUp(At(20f, 0f), true, 5f);
            Assert.That(tool.Set.Placed.Count, Is.EqualTo(2));
            tool.TickPickUp(At(20f, 0f), false, 0f);
            tool.TickPickUp(At(0.1f, 0f), true, 5f);
            Assert.That(tool.Set.Placed.Count, Is.EqualTo(1));
            Assert.That(tool.Set.Placed[0].x, Is.EqualTo(1.5f), "the nearest one went");
            tool.TickPickUp(At(0.1f, 0f), true, 5f);
            Assert.That(tool.Set.Placed.Count, Is.EqualTo(1), "one per hold");
        }

        [Test]
        public void Watering_FollowsGameTime_InItsCircle_AndFloodsWhenForgotten()
        {
            var set = new SprinklerSet();
            set.Add(Vector2.zero);
            int start = Moisture(0f, 0f), far = Moisture(_pair.radiusM + 2f, 0f);
            const float seconds = 60f;
            for (int i = 0; i < 6000; i++)
            {
                set.Water(_grid, _pair, seconds / 6000f);
            }
            int expected = Mathf.FloorToInt(_pair.moisturePerSecond * seconds);
            Assert.That(Moisture(0f, 0f) - start, Is.InRange(expected - 1, expected), "no share is lost at a high frame rate");
            Assert.That(Moisture(_pair.radiusM - 1f, 0f) - start, Is.InRange(expected - 1, expected));
            Assert.That(Moisture(_pair.radiusM + 2f, 0f), Is.EqualTo(far));

            set.Water(_grid, _pair, 480f); // forgotten for a day
            Assert.That(Moisture(0f, 0f), Is.EqualTo(100));
        }

        [Test]
        public void SaveAndRestore_ContinueWithTheSameWater()
        {
            var set = new SprinklerSet();
            set.Add(new Vector2(3f, -4f));
            set.Water(_grid, _pair, 7.3f);
            var again = new SprinklerSet();
            again.Restore(new List<Vector2>(set.Placed), set.Debt);
            Assert.That(again.Placed, Is.EqualTo(set.Placed));
            Assert.That(again.Debt, Is.EqualTo(set.Debt));
        }

        [Test]
        public void Readout_CountsAndKeys()
        {
            var r = new ToolReadout { Tool = HeldTool.Sprinkler, InHand = 1, Placed = 1, Aim = AimState.Low, AimValue = 20 };
            Assert.That(ToolReadoutText.Tab(r.Tool, "5"), Is.EqualTo("FISKİYE · 5"));
            Assert.That(ToolReadoutText.Sprinklers(r), Is.EqualTo("ELDE 1 · YERDE 1"));
            Assert.That(ToolReadoutText.State(r), Is.EqualTo("KURU"));
            Assert.That(ToolReadoutText.SprinklerHint(r, "E", "SOL TIK"), Is.EqualTo("SOL TIK · YERE KOY (BASILI TUT)"));
            r.CanPickUp = true;
            Assert.That(ToolReadoutText.SprinklerHint(r, "E", "SOL TIK"), Is.EqualTo("E · TOPLA (BASILI TUT)"));
            r.CanPickUp = false;
            r.InHand = 0;
            Assert.That(ToolReadoutText.SprinklerHint(r, "E", "SOL TIK"), Is.Empty);
        }

        [Test]
        public void Placeholders_AreInTheData()
        {
            foreach (SprinklerDefinitionSO kit in new[] { _pair, _four })
            {
                Assert.That(kit.modelPrefab, Is.Not.Null);
                Assert.That(kit.modelPrefab.transform.Find("Head"), Is.Not.Null, "turning part");
            }
            var mower = AssetDatabase.LoadAssetAtPath<ToolDefinitionSO>(ProgressionAssetsBuilder.StadiumMowerPath);
            Assert.That(mower.modelPrefab, Is.Not.Null);
            Assert.That(mower.modelPrefab.GetComponentsInChildren<Collider>(true), Is.Empty);
        }

        [Test]
        public void LaserLiner_SettlesOnTheLine_OnlyWithinItsReach()
        {
            IdealLine[] guide = AssetDatabase.LoadAssetAtPath<LineLayoutSO>("Assets/_Project/Data/LineLayout_Default.asset").BuildIdeal();
            float touch = _stadium.pitchWidthM * 0.5f;
            Vector3 near = LinerTool.SnapToGuide(new Vector3(20f, 0f, touch - 0.08f), guide, 0.1f);
            Assert.That(near.z, Is.EqualTo(touch).Within(1e-3f));
            Assert.That(near.x, Is.EqualTo(20f).Within(1e-3f), "sideways only");
            var away = new Vector3(20f, 0f, touch - 0.15f);
            Assert.That(LinerTool.SnapToGuide(away, guide, 0.1f), Is.EqualTo(away));
            var almost = new Vector3(20f, 0f, touch - 0.02f);
            Assert.That(LinerTool.SnapToGuide(almost, guide, 0f), Is.EqualTo(almost), "older carts get no help");
        }

        [Test]
        public void WideFork_KeepsTheSameTool()
        {
            var fork = new RepairTool(AssetDatabase.LoadAssetAtPath<RepairToolDefinitionSO>(StadiumSceneBuilder.RepairDefinitionPath));
            var wide = AssetDatabase.LoadAssetAtPath<RepairToolDefinitionSO>(ProgressionAssetsBuilder.WideForkPath);
            fork.SetDefinition(wide);
            Assert.That(fork.RepairDefinition, Is.SameAs(wide));
            fork.SetDefinition(null);
            Assert.That(fork.RepairDefinition, Is.SameAs(wide));
        }
    }
}
