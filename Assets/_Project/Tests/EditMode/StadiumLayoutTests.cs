using System.Collections.Generic;
using System.Linq;
using Greenkeeper.EditorTools;
using Greenkeeper.Gameplay;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Greenkeeper.Tests
{
    /// <summary>
    /// M.10a surroundings: every position follows the pitch size, nothing but
    /// goals and flags stands inside the walkable area, no prefab collides.
    /// </summary>
    public class StadiumLayoutTests
    {
        private const float Margin = 3f;
        private static readonly Vector2 Full = new Vector2(52.5f, 34f);
        private static readonly Vector2 Small = new Vector2(45f, 27.5f);

        private static StadiumEnvironmentSO Environment =>
            AssetDatabase.LoadAssetAtPath<StadiumEnvironmentSO>(StadiumPropBuilder.EnvironmentPath);

        private static List<StadiumProp> Tier(Vector2 half, int tier) =>
            StadiumLayout.Tier(half, Margin, Environment.TierLayout(tier), Environment.sizes, Environment.seed);

        [Test]
        public void Shared_GoalsAndFlagsSitOnThePitchLines([Values(0, 1)] int size)
        {
            Vector2 half = size == 0 ? Full : Small;
            List<StadiumProp> props = StadiumLayout.Shared(half);
            List<StadiumProp> goals = props.Where(p => p.Kind == StadiumPropKind.Goal).ToList();
            Assert.AreEqual(2, goals.Count);
            foreach (StadiumProp goal in goals)
            {
                Assert.AreEqual(half.x, Mathf.Abs(goal.Position.x), 1e-4f);
                Assert.AreEqual(0f, goal.Position.z, 1e-4f);
                Vector3 front = Quaternion.Euler(0f, goal.YawDeg, 0f) * Vector3.forward;
                Assert.Less(front.x * goal.Position.x, 0f, "A goal opens toward the pitch.");
            }
            List<StadiumProp> flags = props.Where(p => p.Kind == StadiumPropKind.CornerFlag).ToList();
            Assert.AreEqual(4, flags.Count);
            Assert.IsTrue(flags.All(f => Mathf.Approximately(Mathf.Abs(f.Position.x), half.x)
                && Mathf.Approximately(Mathf.Abs(f.Position.z), half.y)));
        }

        [Test]
        public void Tier_EverythingStaysOutsideTheWalkableArea([Values(1, 2)] int tier, [Values(0, 1)] int size)
        {
            Vector2 half = size == 0 ? Full : Small;
            foreach (StadiumProp prop in Tier(half, tier))
            {
                bool inside = Mathf.Abs(prop.Position.x) < half.x + Margin && Mathf.Abs(prop.Position.z) < half.y + Margin;
                Assert.IsFalse(inside, $"{prop.Kind} at {prop.Position}");
            }
        }

        [Test]
        public void Tier_FollowsASmallerPitch([Values(1, 2)] int tier)
        {
            float gap = Environment.TierLayout(tier).fenceGapM + Margin;
            foreach (Vector2 half in new[] { Full, Small })
            {
                List<StadiumProp> fence = Tier(half, tier).Where(p => p.Kind == StadiumPropKind.FencePanel).ToList();
                Assert.AreEqual(half.x + gap, fence.Max(p => p.Position.x), 1e-3f);
                Assert.AreEqual(half.y + gap, fence.Max(p => p.Position.z), 1e-3f);
                float covered = fence.Sum(p => p.Scale.x * Environment.sizes.fencePanelM);
                Assert.AreEqual(4f * (half.x + half.y + 2f * gap), covered, 0.01f, "The fence closes without gaps.");
            }
        }

        [Test]
        public void Tier_BoardsNeverOverlapEachOtherOrTheBuildings([Values(1, 2)] int tier, [Values(0, 1)] int size)
        {
            StadiumPropSizes sizes = Environment.sizes;
            List<StadiumProp> props = Tier(size == 0 ? Full : Small, tier);
            foreach (IGrouping<int, StadiumProp> side in props.Where(p => p.Kind == StadiumPropKind.AdBoard)
                .GroupBy(p => Mathf.RoundToInt(p.YawDeg)))
            {
                bool alongX = side.Key == 0 || side.Key == 180;
                List<float> centres = side.Select(p => alongX ? p.Position.x : p.Position.z).OrderBy(v => v).ToList();
                // The two goal ends have opposite yaws, so each group is one line.
                for (int i = 1; i < centres.Count; i++)
                {
                    Assert.GreaterOrEqual(centres[i] - centres[i - 1], sizes.boardWidthM - 1e-3f);
                }
            }
            foreach (StadiumProp board in props.Where(p => p.Kind == StadiumPropKind.AdBoard && p.Position.z > 0f && Mathf.Approximately(p.YawDeg, 180f)))
            {
                foreach (StadiumProp hut in props.Where(p => p.Kind == StadiumPropKind.Dugout || p.Kind == StadiumPropKind.ToolShed))
                {
                    float width = hut.Kind == StadiumPropKind.Dugout ? sizes.dugoutWidthM : sizes.shedWidthM;
                    Assert.GreaterOrEqual(Mathf.Abs(board.Position.x - hut.Position.x), (width + sizes.boardWidthM) * 0.5f - 1e-3f);
                }
            }
        }

        [Test]
        public void Tiers_DifferAsDesigned()
        {
            int Count(int tier, StadiumPropKind kind) => Tier(Full, tier).Count(p => p.Kind == kind);
            Assert.AreEqual(2, Count(1, StadiumPropKind.FloodlightPole));
            Assert.AreEqual(4, Count(2, StadiumPropKind.FloodlightPole));
            Assert.AreEqual(0, Count(1, StadiumPropKind.Stand));
            Assert.Greater(Count(2, StadiumPropKind.Stand), 0);
            Assert.Greater(Count(2, StadiumPropKind.AdBoard), Count(1, StadiumPropKind.AdBoard));
            Assert.Greater(Environment.tier2.poleHeightM, Environment.tier1.poleHeightM);
        }

        [Test]
        public void Prefabs_ExistWithoutColliders()
        {
            foreach (StadiumPropKind kind in System.Enum.GetValues(typeof(StadiumPropKind)))
            {
                GameObject prefab = Environment.Prefab(kind);
                Assert.IsNotNull(prefab, kind.ToString());
                Assert.IsEmpty(prefab.GetComponentsInChildren<Collider>(true), $"{kind}: a collider would snag the mower.");
            }
        }

        [Test]
        public void Placeholders_CarryTheFinalModelNames()
        {
            StadiumEnvironmentSO e = Environment;
            CollectionAssert.AreEqual(StadiumPropBuilder.PlaceholderNames,
                new[] { e.toolShed.name, e.dugout.name, e.stand.name, e.tree.name });
        }
    }
}
