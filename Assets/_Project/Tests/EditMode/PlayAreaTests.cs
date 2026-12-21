using Greenkeeper.EditorTools;
using Greenkeeper.Gameplay;
using Greenkeeper.Pitch;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Greenkeeper.Tests
{
    /// <summary>
    /// M.8.5a play area: the invisible boundary sits at the pitch lines plus
    /// one data value (StadiumDefinitionSO.boundaryMarginM), the margin has a
    /// floor, the corners are closed, and the y &lt; −5 safety net rule.
    /// </summary>
    public class PlayAreaTests
    {
        private const string StadiumPath = "Assets/_Project/Data/Stadium_Default.asset";

        [Test]
        public void DefaultStadium_MarginIsThreeMetres()
        {
            var stadium = AssetDatabase.LoadAssetAtPath<StadiumDefinitionSO>(StadiumPath);
            Assert.IsNotNull(stadium);
            Assert.That(stadium.boundaryMarginM, Is.EqualTo(3f));
            Assert.That(stadium.PlayAreaHalfExtentsM.x, Is.EqualTo(55.5f).Within(1e-4f));
            Assert.That(stadium.PlayAreaHalfExtentsM.y, Is.EqualTo(37f).Within(1e-4f));
        }

        [Test]
        public void Layout_FloorCoversThePlayArea_TopAtGround()
        {
            PitchBoundary.Box floor = PitchBoundary.Layout(new Vector2(55.5f, 37f), 4f, 1f, 1f)[0];
            Assert.That(floor.Name, Is.EqualTo("Floor"));
            Assert.That(floor.Center.y + floor.Size.y * 0.5f, Is.EqualTo(0f).Within(1e-5f), "floor top flush with the ground plane");
            Assert.That(floor.Size.x, Is.EqualTo(111f).Within(1e-4f));
            Assert.That(floor.Size.z, Is.EqualTo(74f).Within(1e-4f));
        }

        [Test]
        public void Layout_WallsStandOutsideTheMargin_AndCloseTheCorners()
        {
            var half = new Vector2(55.5f, 37f);
            PitchBoundary.Box[] boxes = PitchBoundary.Layout(half, 4f, 1f, 1f);
            Assert.That(boxes.Length, Is.EqualTo(5));
            for (int i = 1; i < boxes.Length; i++)
            {
                Bounds b = new Bounds(boxes[i].Center, boxes[i].Size);
                // Inner face exactly on the play-area edge; nothing inside it.
                float innerX = Mathf.Min(Mathf.Abs(b.min.x), Mathf.Abs(b.max.x));
                float innerZ = Mathf.Min(Mathf.Abs(b.min.z), Mathf.Abs(b.max.z));
                bool xWall = boxes[i].Size.x < boxes[i].Size.z;
                Assert.That(xWall ? innerX : innerZ, Is.EqualTo(xWall ? half.x : half.y).Within(1e-4f), boxes[i].Name);
                Assert.That(b.max.y, Is.GreaterThanOrEqualTo(4f - 1e-4f), boxes[i].Name + " taller than the player");
                Assert.That(b.min.y, Is.LessThanOrEqualTo(0f), boxes[i].Name + " reaches the ground");
            }
            // The ±X walls span the ±Z walls' thickness: every corner point is covered.
            Bounds px = new Bounds(boxes[1].Center, boxes[1].Size);
            Assert.That(px.Contains(new Vector3(half.x + 0.5f, 1f, half.y + 0.5f)), Is.True, "corner closed");
        }

        [Test]
        public void SafetyNet_RespawnsOnlyBelowTheLimit()
        {
            Assert.That(PlayerSafetyNet.ShouldRespawn(-5.01f, -5f), Is.True);
            Assert.That(PlayerSafetyNet.ShouldRespawn(-5f, -5f), Is.False);
            Assert.That(PlayerSafetyNet.ShouldRespawn(0.05f, -5f), Is.False);
        }

        [Test]
        public void Spawn_IsInsideThePlayArea_OnTheGround()
        {
            var stadium = AssetDatabase.LoadAssetAtPath<StadiumDefinitionSO>(StadiumPath);
            Vector3 spawn = StadiumSceneBuilder.PlayerSpawnPosition;
            Assert.That(Mathf.Abs(spawn.x), Is.LessThan(stadium.PlayAreaHalfExtentsM.x));
            Assert.That(Mathf.Abs(spawn.z), Is.LessThan(stadium.PlayAreaHalfExtentsM.y));
            Assert.That(spawn.y, Is.GreaterThanOrEqualTo(0f));
        }
    }
}
