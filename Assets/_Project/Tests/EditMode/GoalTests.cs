using System.Collections.Generic;
using Greenkeeper.EditorTools;
using Greenkeeper.Gameplay;
using Greenkeeper.Pitch;
using Greenkeeper.Tools;
using NUnit.Framework;
using Unity.Collections;
using UnityEditor;
using UnityEngine;

namespace Greenkeeper.Tests
{
    /// <summary>
    /// M.10c solid goals: the player cannot pass the posts or nets and cannot
    /// get behind the goal, while every pitch cell around it can still be mown
    /// and watered and the goal line painted for the same line score.
    /// </summary>
    public class GoalTests
    {
        private const float HalfLength = 52.5f;
        private const float Margin = 3f;
        private const float PlayerRadius = 0.43f; // CharacterController radius + skin

        private StadiumDefinitionSO _stadium;
        private ToolClearance _clearance;

        [SetUp]
        public void SetUp()
        {
            _stadium = AssetDatabase.LoadAssetAtPath<StadiumDefinitionSO>(StadiumSceneBuilder.StadiumDefinitionPath);
            _clearance = new ToolClearance(0.7f, 0.8f);
            Assert.That(_stadium.pitchLengthM * 0.5f, Is.EqualTo(HalfLength));
            Assert.That(_stadium.boundaryMarginM, Is.EqualTo(Margin));
        }

        [Test]
        public void Colliders_StandWhereTheGoalModelsStand()
        {
            var goals = StadiumLayout.Shared(new Vector2(HalfLength, 34f)).FindAll(p => p.Kind == StadiumPropKind.Goal);
            Assert.That(goals.Count, Is.EqualTo(2));
            foreach (StadiumProp goal in goals)
            {
                int side = goal.Position.x > 0f ? 1 : -1;
                PitchBoundary.Box post = GoalLayout.Boxes(HalfLength, Margin, side)[0];
                // The model's post, from StadiumPropBuilder.Goal: x = half width + radius, z = -radius.
                var model = Quaternion.Euler(0f, goal.YawDeg, 0f) * new Vector3(GoalLayout.PostCentreM, 0f, -GoalLayout.PostRadiusM) + goal.Position;
                Assert.That(post.Center.x, Is.EqualTo(model.x).Within(1e-3f));
                Assert.That(Mathf.Abs(post.Center.z), Is.EqualTo(Mathf.Abs(model.z)).Within(1e-3f));
            }
        }

        [Test]
        public void Player_EntersTheMouth_ButNotThePostsNetsOrTheStripBehind([Values(-1, 1)] int side)
        {
            Assert.That(Blocked(side, 0.3f, 0f), Is.False, "in the mouth");
            Assert.That(Blocked(side, GoalLayout.BackStopDepthM - PlayerRadius - 0.01f, 3f), Is.False, "deep in the corner");
            Assert.That(Blocked(side, GoalLayout.BackStopDepthM, 0f), Is.True, "back net");
            Assert.That(Blocked(side, 0f, GoalLayout.PostCentreM), Is.True, "post");
            Assert.That(Blocked(side, 0.8f, -GoalLayout.PostCentreM), Is.True, "side net");
            for (float z = -GoalLayout.PostCentreM; z <= GoalLayout.PostCentreM; z += 0.1f)
            {
                for (float depth = GoalLayout.BackStopDepthM; depth <= Margin; depth += 0.1f)
                {
                    Assert.That(Blocked(side, depth, z), Is.True, $"behind the net at {depth:F1}/{z:F1}");
                }
            }
        }

        [Test]
        public void Camera_NeverReachesTheSlopingNet()
        {
            const float eye = 1.65f;
            Assert.That(GoalLayout.BackStopDepthM, Is.LessThan(GoalLayout.NetDepthAt(eye)));
        }

        [Test]
        public void LoadedPosition_InsideAGoal_MovesToANearbyFreeSpot()
        {
            for (float depth = -0.5f; depth < Margin; depth += 0.13f)
            {
                for (float z = -5f; z <= 5f; z += 0.17f)
                {
                    var saved = new Vector3(HalfLength + depth, 0.05f, z);
                    Vector3 free = GoalLayout.NearestFree(saved, PlayerRadius, HalfLength, Margin);
                    Assert.That(GoalLayout.Blocks(free, PlayerRadius, HalfLength, Margin), Is.False, $"{depth:F2}/{z:F2}");
                    Assert.That(Vector3.Distance(saved, free), Is.LessThan(3.6f));
                    if (!GoalLayout.Blocks(saved, PlayerRadius, HalfLength, Margin))
                    {
                        Assert.That(free, Is.EqualTo(saved), "a free spot is kept exactly");
                    }
                }
            }
        }

        [TestCase(StadiumSceneBuilder.MowerDefinitionPath)]
        [TestCase(StadiumSceneBuilder.MowerProDefinitionPath)]
        public void EveryPitchCellNearTheGoals_CanBeMown(string definitionPath)
        {
            var definition = AssetDatabase.LoadAssetAtPath<ToolDefinitionSO>(definitionPath);
            Rect outline = Outline(definition.modelPrefab, definition.mowForwardOffsetM);
            using (PitchGrid grid = PitchGrid.CreateCentered(_stadium, Allocator.Persistent))
            {
                foreach (Vector3 cell in CellsNearGoals(grid))
                {
                    Assert.That(TryPose(cell, definition.mowForwardOffsetM, outline, out Vector3 player, out Vector3 forward),
                        Is.True, $"no standing spot to mow {cell}");
                    grid.TryWorldToCell(cell, out int x, out int y);
                    int i = grid.IndexOf(x, y);
                    grid.Cells[i] = new CellState { GrassHeightMm = new Unity.Mathematics.half(55f), Health = 70 };
                    var mower = new MowerTool(definition);
                    mower.OnEquip(default);
                    mower.OnUseHeld(new ToolContext(player, forward, default, grid, _ => { }), 0.02f);
                    Assert.That((float)grid.Cells[i].GrassHeightMm, Is.LessThan(54f), $"not cut at {cell}");
                }
            }
        }

        [Test]
        public void EveryPitchCellNearTheGoals_CanBeWatered()
        {
            var definition = AssetDatabase.LoadAssetAtPath<HoseToolDefinitionSO>(StadiumSceneBuilder.HoseDefinitionPath);
            var outline = new Rect(0.2f, 0.1f, 0.1f, 0.6f); // nozzle in the right hand
            using (PitchGrid grid = PitchGrid.CreateCentered(_stadium, Allocator.Persistent))
            {
                foreach (Vector3 cell in CellsNearGoals(grid))
                {
                    Assert.That(TryPose(cell, 3f, outline, out Vector3 player, out Vector3 forward), Is.True, $"no spot to water {cell}");
                    grid.TryWorldToCell(cell, out int x, out int y);
                    int i = grid.IndexOf(x, y);
                    grid.Cells[i] = new CellState { Moisture = 0 };
                    Vector3 eye = player + Vector3.up * 1.65f;
                    var hose = new HoseTool(definition);
                    var ctx = new ToolContext(player, forward, new Ray(eye, (cell - eye).normalized), grid, _ => { });
                    for (int f = 0; f < 50; f++)
                    {
                        hose.OnUseHeld(ctx, 0.02f);
                    }
                    Assert.That(grid.Cells[i].Moisture, Is.GreaterThan(0), $"still dry at {cell}");
                }
            }
        }

        [TestCase(StadiumSceneBuilder.LinerDefinitionPath)]
        [TestCase(StadiumSceneBuilder.LinerProDefinitionPath)]
        public void GoalLine_PaintsFully_WithTheSameLineScore(string definitionPath)
        {
            var definition = AssetDatabase.LoadAssetAtPath<LinerToolDefinitionSO>(definitionPath);
            var baseModel = AssetDatabase.LoadAssetAtPath<LinerToolDefinitionSO>(StadiumSceneBuilder.LinerDefinitionPath).modelPrefab;
            Rect outline = Outline(definition.modelPrefab != null ? definition.modelPrefab : baseModel, definition.forwardOffsetM);
            var layout = AssetDatabase.LoadAssetAtPath<LineLayoutSO>(StadiumSceneBuilder.LineLayoutPath);
            LineScoreParams p = layout.ToScoreParams();
            IdealLine[] ideal = LineGeometry.Generate(105f, 68f, 0.25f);

            using (PitchGrid grid = PitchGrid.CreateCentered(_stadium, Allocator.Persistent))
            {
                LineScoreReport open = LineSmoothnessScorer.Score(PaintGoalLines(definition, grid, outline, solid: false), ideal, p);
                LineScoreReport solid = LineSmoothnessScorer.Score(PaintGoalLines(definition, grid, outline, solid: true), ideal, p);
                Assert.That(solid.OverallCoverage, Is.EqualTo(open.OverallCoverage), "same coverage as with open goals");
                Assert.That(solid.OverallAvgDeviationCm, Is.EqualTo(open.OverallAvgDeviationCm).Within(1e-3f));
                Assert.That(solid.StrayPointCount, Is.EqualTo(open.StrayPointCount));
                int goalLines = 0;
                foreach (LineElementScore e in solid.Elements)
                {
                    if (e.Type == LineElementType.GoalLine)
                    {
                        goalLines++;
                        Assert.That(e.CoverageRatio, Is.EqualTo(1f), "goal line painted from corner to corner");
                    }
                }
                Assert.That(goalLines, Is.EqualTo(2));
            }
        }

        [Test]
        public void ToolModel_NeverSitsInANet_WhereThePlayerCanStand()
        {
            var definition = AssetDatabase.LoadAssetAtPath<ToolDefinitionSO>(StadiumSceneBuilder.MowerDefinitionPath);
            Rect outline = Outline(definition.modelPrefab, definition.mowForwardOffsetM);
            int moved = 0;
            for (float x = HalfLength - 3f; x < HalfLength + Margin; x += 0.31f)
            {
                for (float z = -6.5f; z <= 6.5f; z += 0.29f)
                {
                    var player = new Vector3(x, 0f, z);
                    if (GoalLayout.Blocks(player, PlayerRadius, HalfLength, Margin))
                    {
                        continue;
                    }
                    for (int yaw = 0; yaw < 360; yaw += 15)
                    {
                        Vector3 forward = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
                        ToolClearance.Result r = _clearance.Resolve(player, forward, outline, HalfLength);
                        if (r.PlayerPush == Vector3.zero)
                        {
                            Vector3 again = r.LocalOffset;
                            var shifted = new Rect(outline.x + again.x, outline.y + again.z, outline.width, outline.height);
                            Assert.That(_clearance.Resolve(player, forward, shifted, HalfLength).LocalOffset, Is.EqualTo(Vector3.zero),
                                $"model still in the net at {player}, yaw {yaw}");
                        }
                        else
                        {
                            Assert.That(_clearance.Resolve(player + r.PlayerPush, forward, outline, HalfLength).PlayerPush,
                                Is.EqualTo(Vector3.zero), "one push is enough");
                        }
                        moved += r.LocalOffset != Vector3.zero ? 1 : 0;
                    }
                }
            }
            Assert.That(moved, Is.GreaterThan(100), "Precondition: nets were in the way.");
            Assert.That(_clearance.Resolve(Vector3.zero, Vector3.right, outline, HalfLength).LocalOffset, Is.EqualTo(Vector3.zero), "midfield");
        }

        // ------------------------------------------------------------ helpers

        private static bool Blocked(int side, float depth, float z) =>
            GoalLayout.Blocks(new Vector3(side * (HalfLength + depth), 0f, z), PlayerRadius, HalfLength, Margin);

        private bool CanStand(Vector3 player, Vector3 forward, Rect outline)
        {
            Vector2 play = _stadium.PlayAreaHalfExtentsM - new Vector2(PlayerRadius, PlayerRadius);
            return Mathf.Abs(player.x) <= play.x && Mathf.Abs(player.z) <= play.y
                && !GoalLayout.Blocks(player, PlayerRadius, HalfLength, Margin)
                && _clearance.Resolve(player, forward, outline, HalfLength).PlayerPush == Vector3.zero;
        }

        private bool TryPose(Vector3 target, float reach, Rect outline, out Vector3 player, out Vector3 forward)
        {
            for (int yaw = 0; yaw < 360; yaw += 15)
            {
                forward = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
                player = target - forward * reach;
                player.y = 0f;
                if (CanStand(player, forward, outline))
                {
                    return true;
                }
            }
            player = forward = default;
            return false;
        }

        private static IEnumerable<Vector3> CellsNearGoals(PitchGrid grid)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                for (float x = HalfLength - 0.25f; x > HalfLength - 3f; x -= 0.5f)
                {
                    for (float z = -7.25f; z <= 7.25f; z += 0.5f)
                    {
                        yield return new Vector3(side * x, 0f, z);
                    }
                }
            }
        }

        private static Rect Outline(GameObject prefab, float forwardOffset)
        {
            Assert.IsNotNull(prefab);
            var player = new GameObject("Player");
            try
            {
                GameObject model = Object.Instantiate(prefab, player.transform, false);
                model.transform.localPosition = new Vector3(0f, 0f, forwardOffset);
                return ToolController.MeasureFootprint(player.transform, model.transform);
            }
            finally
            {
                Object.DestroyImmediate(player);
            }
        }

        /// <summary>Walks both goal lines in both directions with the trigger held wherever the player can stand.</summary>
        private List<LineStroke> PaintGoalLines(LinerToolDefinitionSO definition, PitchGrid grid, Rect outline, bool solid)
        {
            var liner = new LinerTool(definition);
            liner.OnEquip(default);
            for (int side = -1; side <= 1; side += 2)
            {
                foreach (Vector3 forward in new[] { Vector3.forward, Vector3.back })
                {
                    for (float t = -35.5f; t <= 35.5f; t += 0.05f)
                    {
                        var player = new Vector3(side * HalfLength, 0f, t * forward.z);
                        float paint = player.z + forward.z * definition.forwardOffsetM;
                        var ctx = new ToolContext(player, forward, default, grid, _ => { });
                        if (Mathf.Abs(paint) <= 34f && (!solid || CanStand(player, forward, outline)))
                        {
                            liner.OnUseHeld(ctx, 0.02f);
                        }
                        else
                        {
                            liner.OnUseReleased(ctx);
                        }
                    }
                    liner.OnUseReleased(default);
                }
            }
            return new List<LineStroke>(liner.Strokes);
        }
    }
}
