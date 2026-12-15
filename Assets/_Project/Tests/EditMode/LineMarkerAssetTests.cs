using System.Linq;
using Greenkeeper.EditorTools;
using Greenkeeper.Tools;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Greenkeeper.Tests
{
    /// <summary>
    /// Asset contract for the line marker model (ART_DIRECTION §4, ASSET_LIST #2):
    /// budget, project material, no colliders, importer settings, a ~1 m
    /// handle that stays in view at a 20° downward look, and a paint point
    /// (prefab root = forwardOffsetM ahead of the player) under the cart just
    /// ahead of the rear wheels, so the line trails out between them.
    /// </summary>
    public class LineMarkerAssetTests
    {
        private const string ModelPath = "Assets/_Project/Art/Models/Tools/SM_LineMarker.fbx";
        private const string PrefabPath = "Assets/_Project/Prefabs/PF_LineMarker.prefab";
        private const string MaterialsDir = "Assets/_Project/Art/Materials/";
        private const int MinTris = 3000;
        private const int MaxTris = 8000;

        // First-person view, as on the Player prefab / Stadium camera.
        private const float EyeHeightM = 1.65f;
        private const float VerticalFovDeg = 60f;
        private const float LookDownDeg = 20f;

        private static LinerToolDefinitionSO LoadBase()
        {
            var definition = AssetDatabase.LoadAssetAtPath<LinerToolDefinitionSO>(StadiumSceneBuilder.LinerDefinitionAssetPath);
            Assert.IsNotNull(definition, "Liner definition missing.");
            return definition;
        }

        private static GameObject LoadPrefab()
        {
            LinerToolDefinitionSO definition = LoadBase();
            Assert.IsNotNull(definition.modelPrefab, "Liner definition has no model prefab.");
            Assert.AreEqual(PrefabPath, AssetDatabase.GetAssetPath(definition.modelPrefab));
            return definition.modelPrefab;
        }

        /// <summary>Mesh vertices in prefab-root (= paint point) space.</summary>
        private static Vector3[] RootSpaceVertices(GameObject prefab)
        {
            MeshFilter filter = prefab.GetComponentInChildren<MeshFilter>();
            Matrix4x4 toRoot = prefab.transform.worldToLocalMatrix * filter.transform.localToWorldMatrix;
            return filter.sharedMesh.vertices.Select(v => toRoot.MultiplyPoint3x4(v)).ToArray();
        }

        [Test]
        public void ModelPrefab_MeshIsWithinToolTriangleBudget()
        {
            Mesh mesh = LoadPrefab().GetComponentInChildren<MeshFilter>().sharedMesh;
            long tris = 0;
            for (int s = 0; s < mesh.subMeshCount; s++)
            {
                tris += mesh.GetIndexCount(s) / 3;
            }
            Assert.That(tris, Is.InRange(MinTris, MaxTris));
        }

        [Test]
        public void ModelPrefab_UsesProjectMaterialsOnePerSubmesh()
        {
            GameObject prefab = LoadPrefab();
            MeshRenderer renderer = prefab.GetComponentInChildren<MeshRenderer>();
            Mesh mesh = prefab.GetComponentInChildren<MeshFilter>().sharedMesh;

            Assert.AreEqual(mesh.subMeshCount, renderer.sharedMaterials.Length);
            Assert.LessOrEqual(renderer.sharedMaterials.Length, 2, "ART_DIRECTION: at most 2 materials.");
            foreach (Material material in renderer.sharedMaterials)
            {
                Assert.IsNotNull(material);
                StringAssert.StartsWith(MaterialsDir, AssetDatabase.GetAssetPath(material));
            }
        }

        [Test]
        public void ModelPrefab_HasNoColliders()
        {
            Assert.IsEmpty(LoadPrefab().GetComponentsInChildren<Collider>(true));
        }

        [Test]
        public void ModelImporter_NoEmbeddedMaterialsAnimationCamerasOrLights()
        {
            var importer = (ModelImporter)AssetImporter.GetAtPath(ModelPath);
            Assert.IsNotNull(importer);
            Assert.AreEqual(ModelImporterMaterialImportMode.None, importer.materialImportMode);
            Assert.IsFalse(importer.importAnimation);
            Assert.IsFalse(importer.importCameras);
            Assert.IsFalse(importer.importLights);
        }

        [Test]
        public void ModelPrefab_StandsOnGroundWithHandleAboutOneMeter()
        {
            Vector3[] vertices = RootSpaceVertices(LoadPrefab());
            Assert.AreEqual(0f, vertices.Min(v => v.y), 0.01f, "Model bottom sits on the ground.");
            Assert.AreEqual(1f, vertices.Max(v => v.y), 0.05f, "Handle grip ~1.0 m (scale factor ~1.47).");
        }

        [Test]
        public void Handle_IsInViewAtTwentyDegreesDown()
        {
            LinerToolDefinitionSO definition = LoadBase();
            Vector3[] vertices = RootSpaceVertices(LoadPrefab());
            float gripTop = vertices.Max(v => v.y);
            Vector3 grip = vertices.Where(v => v.y > gripTop - 0.05f).OrderBy(v => v.z).Last();

            float distanceM = definition.forwardOffsetM + grip.z;
            float depressionDeg = Mathf.Atan2(EyeHeightM - grip.y, distanceM) * Mathf.Rad2Deg;
            float screenBottomDeg = LookDownDeg + VerticalFovDeg * 0.5f;
            Assert.Greater(distanceM, 0.3f, "Grip is ahead of the player, not inside the camera.");
            Assert.Less(depressionDeg, screenBottomDeg, "Grip is above the bottom screen edge at a 20° look-down.");
        }

        [Test]
        public void PaintPoint_IsUnderCartJustAheadOfRearWheels()
        {
            Vector3[] vertices = RootSpaceVertices(LoadPrefab());
            Vector3[] ground = vertices.Where(v => v.y < 0.02f).ToArray();
            Vector3[] behind = ground.Where(v => v.z < 0f).ToArray();
            Vector3[] ahead = ground.Where(v => v.z > 0f).ToArray();

            Assert.IsNotEmpty(behind, "Rear wheels touch the ground behind the paint point.");
            Assert.IsNotEmpty(ahead, "Front wheels touch the ground ahead of the paint point.");
            Assert.That(behind.Max(v => v.z), Is.InRange(-0.25f, 0f), "Rear wheel contact just behind the paint point.");
            Assert.That(behind.Min(v => v.x), Is.LessThan(-0.1f), "A rear wheel on each side...");
            Assert.That(behind.Max(v => v.x), Is.GreaterThan(0.1f), "...so the line trails out between them.");

            // Nothing of the cart reaches the ground at the paint point itself.
            Assert.IsFalse(ground.Any(v => Mathf.Abs(v.x) < 0.1f && Mathf.Abs(v.z) < 0.1f),
                "No geometry touches the ground on the painted line.");
        }

        [Test]
        public void LinerPro_KeepsBaseModelAndPaintPoint()
        {
            LinerToolDefinitionSO liner = LoadBase();
            var linerPro = AssetDatabase.LoadAssetAtPath<LinerToolDefinitionSO>(StadiumSceneBuilder.LinerProDefinitionPath);
            Assert.IsNotNull(linerPro);

            Assert.AreSame(LoadPrefab(), ToolVisualResolver.Resolve(linerPro.modelPrefab, liner.modelPrefab));
            Assert.AreEqual(liner.forwardOffsetM, linerPro.forwardOffsetM, 1e-5f,
                "Pro shares the base model, so the paint point must match it.");
        }
    }
}
