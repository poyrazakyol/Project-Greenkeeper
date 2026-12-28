using System.Collections.Generic;
using System.IO;
using Greenkeeper.Gameplay;
using Greenkeeper.Pitch;
using Greenkeeper.Tools;
using UnityEditor;
using UnityEngine;

namespace Greenkeeper.EditorTools
{
    /// <summary>
    /// Builds the stadium surroundings assets (M.10a): simple coded meshes,
    /// their shared materials, the prefabs and the environment asset. Meshes
    /// and materials keep their GUIDs on a rebuild. SM_ToolShed, SM_Dugout,
    /// SM_Stand_Small and SM_Tree_A are placeholders: an existing prefab of
    /// those is never overwritten, so a final model put into it survives.
    /// </summary>
    public static class StadiumPropBuilder
    {
        public const string ModelsDir = "Assets/_Project/Art/Models/Stadium";
        public const string MaterialsDir = "Assets/_Project/Art/Materials";
        public const string PrefabsDir = "Assets/_Project/Prefabs/Environment";
        public const string EnvironmentPath = "Assets/_Project/Data/StadiumEnvironment_Default.asset";
        public const string AdAtlasPath = ModelsDir + "/T_AdBoards_Albedo.png";
        public const int AdCount = 6;
        private const int AdRows = 8;

        /// <summary>Placeholder prefabs, named like the models that will replace them.</summary>
        public const string WindShaderName = "Greenkeeper/PropWind"; // M.10b

        public const string MoleHeapPath = PrefabsDir + "/PF_MoleHeap.prefab"; // M.10d
        public const string ConePath = PrefabsDir + "/PF_TrainingCone.prefab";
        /// <summary>Tool placeholders until M.10e; an existing prefab is never overwritten.</summary>
        public const string StadiumMowerPath = "Assets/_Project/Prefabs/PF_Mower_Stadium.prefab";
        public const string SprinklerPath = "Assets/_Project/Prefabs/PF_Sprinkler.prefab";
        public const string FuelPointPath = PrefabsDir + "/PF_FuelPoint.prefab";

        public static readonly string[] PlaceholderNames = { "SM_ToolShed", "SM_Dugout", "SM_Stand_Small", "SM_Tree_A" };

        private static Material _white, _steel, _concrete, _wood, _roof, _leaf, _bark, _seat, _flag, _lamp, _dark, _net, _chain, _ads, _soil, _cone, _fuel;

        public static StadiumEnvironmentSO Ensure()
        {
            Directory.CreateDirectory(ModelsDir);
            Directory.CreateDirectory(PrefabsDir);
            AssetDatabase.Refresh();
            EnsureMaterials();

            var environment = AssetDatabase.LoadAssetAtPath<StadiumEnvironmentSO>(EnvironmentPath);
            if (environment == null)
            {
                environment = ScriptableObject.CreateInstance<StadiumEnvironmentSO>();
                AssetDatabase.CreateAsset(environment, EnvironmentPath);
            }
            StadiumPropSizes sizes = environment.sizes;

            environment.goal = SavePrefab("PF_Goal", SaveMesh("SM_Goal", Goal()), true);
            environment.cornerFlag = SavePrefab("PF_CornerFlag", SaveMesh("SM_CornerFlag", CornerFlag()), true);
            environment.fencePanel = SavePrefab("PF_FencePanel", SaveMesh("SM_FencePanel", FencePanel(sizes.fencePanelM)), false);
            environment.adBoardMeshes = new Mesh[AdCount];
            (Mesh mesh, Material[] materials) board = default;
            for (int i = 0; i < AdCount; i++)
            {
                board = SaveMesh("SM_AdBoard_" + (i + 1), AdBoard(sizes.boardWidthM, i));
                environment.adBoardMeshes[i] = board.mesh;
            }
            environment.adBoard = SavePrefab("PF_AdBoard", board, true);
            environment.floodlightPole = SavePrefab("PF_FloodlightPole",
                SaveMesh("SM_FloodlightPole", FloodlightPole(sizes.poleModelHeightM)), true);
            environment.floodlightGlass = _lamp;
            environment.toolShed = SavePlaceholder("SM_ToolShed", ToolShed(sizes.shedWidthM));
            environment.dugout = SavePlaceholder("SM_Dugout", Dugout(sizes.dugoutWidthM));
            environment.stand = SavePlaceholder("SM_Stand_Small", Stand(sizes.standWidthM));
            environment.tree = SavePlaceholder("SM_Tree_A", Tree());
            SavePrefab("PF_MoleHeap", SaveMesh("SM_MoleHeap", MoleHeap()), true);
            SavePrefab("PF_TrainingCone", SaveMesh("SM_TrainingCone", TrainingCone()), true);
            SavePrefab("PF_FuelPoint", SaveMesh("SM_FuelPoint", FuelPoint()), true);
            EnsureToolPlaceholders();
            EditorUtility.SetDirty(environment);
            AssetDatabase.SaveAssets();
            return environment;
        }

        private static void EnsureToolPlaceholders()
        {
            GameObject mower = SaveToolPlaceholder(StadiumMowerPath, "SM_Mower_Stadium", StadiumMower(), null, Vector3.zero);
            var mowerData = AssetDatabase.LoadAssetAtPath<ToolDefinitionSO>(ProgressionAssetsBuilder.StadiumMowerPath);
            if (mowerData.modelPrefab == null)
            {
                mowerData.modelPrefab = mower;
                EditorUtility.SetDirty(mowerData);
            }
            GameObject sprinkler = SaveToolPlaceholder(SprinklerPath, "SM_Sprinkler", SprinklerBody(), SprinklerHead(),
                new Vector3(0f, 0.42f, 0f));
            foreach (string path in new[] { ProgressionAssetsBuilder.SprinklerPairPath, ProgressionAssetsBuilder.SprinklerFourPath })
            {
                var kit = AssetDatabase.LoadAssetAtPath<SprinklerDefinitionSO>(path);
                if (kit.modelPrefab == null)
                {
                    kit.modelPrefab = sprinkler;
                    EditorUtility.SetDirty(kit);
                }
            }
        }

        /// <summary>Body mesh on the root, an optional turning part as child "Head".</summary>
        private static GameObject SaveToolPlaceholder(string path, string meshName, Shape body, Shape head, Vector3 headAt)
        {
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (existing != null)
            {
                return existing;
            }
            var root = new GameObject(Path.GetFileNameWithoutExtension(path));
            try
            {
                Attach(root, SaveMesh(meshName, body));
                if (head != null)
                {
                    var part = new GameObject("Head");
                    part.transform.SetParent(root.transform, false);
                    part.transform.localPosition = headAt;
                    Attach(part, SaveMesh(meshName + "_Head", head));
                }
                return PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        private static void Attach(GameObject go, (Mesh mesh, Material[] materials) part)
        {
            go.AddComponent<MeshFilter>().sharedMesh = part.mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = part.materials;
        }

        // ---------------------------------------------------------------- props

        private static Shape Goal()
        {
            // Sizes come from GoalLayout, which also builds the colliders.
            const float half = GoalLayout.HalfWidthM, height = GoalLayout.HeightM, r = GoalLayout.PostRadiusM;
            const float depthTop = GoalLayout.NetDepthTopM, depthBottom = GoalLayout.NetDepthBottomM;
            var s = new Shape();
            foreach (float x in new[] { -half - r, half + r })
            {
                s.Tube(_white, new Vector3(x, 0f, -r), new Vector3(x, height + r, -r), r, 14);
                s.Tube(_white, new Vector3(x, 0.03f, -r), new Vector3(x, 0.03f, -depthBottom), 0.03f, 8);
                s.Tube(_white, new Vector3(x, height, -r), new Vector3(x, height, -depthTop), 0.025f, 8);
                s.Tube(_white, new Vector3(x, height, -depthTop), new Vector3(x, 0.03f, -depthBottom), 0.025f, 8);
                // Side net: split so the UVs stay in metres on the slanted outline.
                s.Cloth(_net, 8, 8, Pinned, new Vector3(x, 0f, -r), new Vector3(x, 0f, -depthBottom), new Vector3(x, height, -depthTop), new Vector3(x, height, -r),
                    new Vector2(0f, 0f), new Vector2(depthBottom, 0f), new Vector2(depthTop, height), new Vector2(0f, height));
            }
            s.Tube(_white, new Vector3(-half - 2f * r, height + r, -r), new Vector3(half + 2f * r, height + r, -r), r, 14);
            s.Tube(_white, new Vector3(-half - r, 0.03f, -depthBottom), new Vector3(half + r, 0.03f, -depthBottom), 0.03f, 8);
            float w = 2f * half;
            float slant = Mathf.Sqrt(height * height + (depthBottom - depthTop) * (depthBottom - depthTop));
            s.Cloth(_net, 20, 8, Pinned, new Vector3(-half, 0f, -depthBottom), new Vector3(half, 0f, -depthBottom), new Vector3(half, height, -depthTop), new Vector3(-half, height, -depthTop),
                Vector2.zero, new Vector2(w, 0f), new Vector2(w, slant), new Vector2(0f, slant));
            s.Cloth(_net, 20, 4, Pinned, new Vector3(-half, height, -depthTop), new Vector3(half, height, -depthTop), new Vector3(half, height, 0f), new Vector3(-half, height, 0f),
                Vector2.zero, new Vector2(w, 0f), new Vector2(w, depthTop), new Vector2(0f, depthTop));
            return s;
        }

        /// <summary>A net is tied on all four sides and hangs free in the middle.</summary>
        private static float Pinned(float u, float v) => Mathf.Sin(u * Mathf.PI) * Mathf.Sin(v * Mathf.PI);

        private static Shape CornerFlag()
        {
            var s = new Shape();
            s.Tube(_white, Vector3.zero, new Vector3(0f, 1.55f, 0f), 0.018f, 10);
            var a = new Vector3(0f, 1.53f, 0f);
            var b = new Vector3(0f, 1.18f, 0f);
            var tip = new Vector3(0.42f, 1.36f, 0.06f);
            // Free at the tip, tied to the pole; both faces share the motion.
            s.Cloth(_flag, 8, 1, (u, v) => u, b, tip, tip, a, Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
            s.Cloth(_flag, 8, 1, (u, v) => u, a, tip, tip, b, Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
            return s;
        }

        private static Shape FencePanel(float width)
        {
            const float height = 1.8f;
            var s = new Shape();
            float half = width * 0.5f;
            s.Tube(_steel, new Vector3(-half, 0f, 0f), new Vector3(-half, height + 0.05f, 0f), 0.03f, 8);
            s.Tube(_steel, new Vector3(-half, height, 0f), new Vector3(half, height, 0f), 0.02f, 6);
            s.Quad(_chain, new Vector3(-half, 0.03f, 0f), new Vector3(half, 0.03f, 0f), new Vector3(half, height, 0f), new Vector3(-half, height, 0f),
                Vector2.zero, new Vector2(width, 0f), new Vector2(width, height), new Vector2(0f, height));
            return s;
        }

        private static Shape AdBoard(float width, int ad)
        {
            const float height = 1f, bottom = 0.05f, depth = 0.05f;
            var s = new Shape();
            float half = width * 0.5f;
            float v1 = 1f - ad / (float)AdRows;
            float v0 = v1 - 1f / AdRows;
            const float inset = 0.001f;
            s.Quad(_ads, new Vector3(half, bottom, depth), new Vector3(-half, bottom, depth), new Vector3(-half, bottom + height, depth), new Vector3(half, bottom + height, depth),
                new Vector2(0f, v0 + inset), new Vector2(1f, v0 + inset), new Vector2(1f, v1 - inset), new Vector2(0f, v1 - inset));
            s.Box(_steel, new Vector3(0f, bottom + height * 0.5f, 0f), new Vector3(width + 0.04f, height + 0.04f, depth * 1.9f));
            foreach (float x in new[] { -half * 0.7f, half * 0.7f })
            {
                s.Tube(_steel, new Vector3(x, height * 0.8f, -depth), new Vector3(x, 0f, -0.45f), 0.02f, 6);
            }
            return s;
        }

        private static Shape FloodlightPole(float height)
        {
            var s = new Shape();
            s.Box(_concrete, new Vector3(0f, 0.15f, 0f), new Vector3(0.7f, 0.3f, 0.7f));
            s.Tube(_steel, new Vector3(0f, 0.3f, 0f), new Vector3(0f, height, 0f), 0.11f, 12, 0.07f);
            s.Tube(_steel, new Vector3(-1.1f, height, 0f), new Vector3(1.1f, height, 0f), 0.04f, 8);
            for (int i = 0; i < 4; i++)
            {
                float x = -0.93f + i * 0.62f;
                Quaternion tilt = Quaternion.Euler(28f, 0f, 0f);
                var centre = new Vector3(x, height + 0.08f, 0.14f);
                s.Box(_dark, centre, new Vector3(0.46f, 0.36f, 0.16f), tilt);
                Vector3 R(float px, float py) => centre + tilt * new Vector3(px, py, 0.085f);
                s.Quad(_lamp, R(0.2f, -0.15f), R(-0.2f, -0.15f), R(-0.2f, 0.15f), R(0.2f, 0.15f));
            }
            return s;
        }

        private static Shape ToolShed(float width)
        {
            const float depth = 3f, wall = 2.2f, ridge = 3f;
            var s = new Shape();
            s.Box(_concrete, new Vector3(0f, 0.06f, 0f), new Vector3(width + 0.3f, 0.12f, depth + 0.3f));
            s.Box(_wood, new Vector3(0f, 0.12f + wall * 0.5f, 0f), new Vector3(width, wall, depth));
            float hw = width * 0.5f, hd = depth * 0.5f, y0 = 0.12f + wall, y1 = 0.12f + ridge;
            s.Quad(_wood, new Vector3(hw, y0, hd), new Vector3(-hw, y0, hd), new Vector3(0f, y1, hd), new Vector3(0f, y1, hd));
            s.Quad(_wood, new Vector3(-hw, y0, -hd), new Vector3(hw, y0, -hd), new Vector3(0f, y1, -hd), new Vector3(0f, y1, -hd));
            float angle = Mathf.Atan2(ridge - wall, hw) * Mathf.Rad2Deg;
            float slope = Mathf.Sqrt(hw * hw + (ridge - wall) * (ridge - wall)) + 0.35f;
            foreach (float side in new[] { -1f, 1f })
            {
                Quaternion q = Quaternion.Euler(0f, 0f, -side * angle);
                s.Box(_roof, new Vector3(0f, y1 + 0.03f, 0f) + q * new Vector3(side * slope * 0.5f, 0f, 0f), new Vector3(slope, 0.07f, depth + 0.5f), q);
            }
            s.Box(_roof, new Vector3(-0.6f, 1.12f, hd + 0.02f), new Vector3(1.5f, 2f, 0.06f));
            s.Box(_white, new Vector3(1.1f, 1.45f, hd + 0.02f), new Vector3(0.95f, 0.75f, 0.05f));
            s.Box(_dark, new Vector3(1.1f, 1.45f, hd + 0.04f), new Vector3(0.8f, 0.6f, 0.05f));
            return s;
        }

        private static Shape Dugout(float width)
        {
            const float depth = 1.4f, height = 2f;
            var s = new Shape();
            float hw = width * 0.5f;
            s.Box(_concrete, new Vector3(0f, 0.05f, 0f), new Vector3(width + 0.2f, 0.1f, depth + 0.2f));
            s.Box(_roof, new Vector3(0f, height * 0.5f + 0.1f, -depth * 0.5f), new Vector3(width, height, 0.05f));
            foreach (float x in new[] { -hw, hw })
            {
                s.Box(_roof, new Vector3(x, height * 0.5f + 0.1f, 0f), new Vector3(0.05f, height, depth));
            }
            s.Box(_white, new Vector3(0f, height + 0.16f, 0.08f), new Vector3(width + 0.16f, 0.08f, depth + 0.3f), Quaternion.Euler(-6f, 0f, 0f));
            s.Box(_wood, new Vector3(0f, 0.5f, -0.32f), new Vector3(width - 0.3f, 0.07f, 0.4f));
            for (int i = 0; i < 4; i++)
            {
                s.Box(_steel, new Vector3(-hw + 0.5f + i * (width - 1f) / 3f, 0.28f, -0.32f), new Vector3(0.06f, 0.4f, 0.3f));
            }
            return s;
        }

        private static Shape Stand(float width)
        {
            const int rows = 5;
            const float tread = 0.85f, rise = 0.42f, depth = rows * tread;
            var s = new Shape();
            for (int r = 0; r < rows; r++)
            {
                float top = 0.45f + r * rise;
                float z = depth * 0.5f - (r + 0.5f) * tread;
                s.Box(_concrete, new Vector3(0f, top * 0.5f, z), new Vector3(width, top, tread));
                int seats = Mathf.FloorToInt((width - 1.2f) / 0.55f);
                for (int i = 0; i < seats; i++)
                {
                    float x = (i - (seats - 1) * 0.5f) * 0.55f;
                    s.Box(_seat, new Vector3(x, top + 0.38f, z - 0.05f), new Vector3(0.44f, 0.05f, 0.4f));
                    s.Box(_seat, new Vector3(x, top + 0.58f, z - 0.25f), new Vector3(0.44f, 0.36f, 0.05f));
                }
            }
            float back = 0.45f + (rows - 1) * rise;
            s.Tube(_white, new Vector3(-width * 0.5f, back + 1.05f, -depth * 0.5f + 0.05f), new Vector3(width * 0.5f, back + 1.05f, -depth * 0.5f + 0.05f), 0.03f, 6);
            for (int i = 0; i <= 4; i++)
            {
                float x = -width * 0.5f + 0.04f + i * (width - 0.08f) / 4f;
                s.Tube(_white, new Vector3(x, back, -depth * 0.5f + 0.05f), new Vector3(x, back + 1.05f, -depth * 0.5f + 0.05f), 0.025f, 6);
            }
            return s;
        }

        /// <summary>Heap of loose soil, 1.2 m wide (DayEventProfileSO.heapRadiusM); half of each blob is under ground.</summary>
        private static Shape MoleHeap()
        {
            var s = new Shape();
            s.Blob(_soil, Vector3.zero, new Vector3(0.62f, 0.34f, 0.58f), 11);
            s.Blob(_soil, new Vector3(0.28f, 0f, 0.2f), new Vector3(0.34f, 0.22f, 0.32f), 12);
            s.Blob(_soil, new Vector3(-0.3f, 0f, 0.14f), new Vector3(0.3f, 0.17f, 0.34f), 13);
            s.Blob(_soil, new Vector3(0.05f, 0f, -0.36f), new Vector3(0.36f, 0.14f, 0.26f), 14);
            return s;
        }

        private static Shape TrainingCone()
        {
            var s = new Shape();
            s.Box(_cone, new Vector3(0f, 0.015f, 0f), new Vector3(0.3f, 0.03f, 0.3f));
            s.Tube(_cone, new Vector3(0f, 0.03f, 0f), new Vector3(0f, 0.2f, 0f), 0.11f, 16, 0.068f);
            s.Tube(_white, new Vector3(0f, 0.2f, 0f), new Vector3(0f, 0.3f, 0f), 0.069f, 16, 0.044f);
            s.Tube(_cone, new Vector3(0f, 0.3f, 0f), new Vector3(0f, 0.4f, 0f), 0.044f, 16, 0.02f);
            return s;
        }

        /// <summary>
        /// Reel mower, 1.2 m cut. The root is the cut anchor; the body stands
        /// 0.54 m ahead of it like the other mowers, so the handle is in view
        /// (ART_DIRECTION §4).
        /// </summary>
        private static Shape StadiumMower()
        {
            var s = new Shape();
            const float z = 0.54f, side = 0.62f;
            Vector3 At(float x, float y, float dz) => new Vector3(x, y, z + dz);
            foreach (float x in new[] { -side, side })
            {
                s.Box(_roof, At(x, 0.23f, 0.02f), new Vector3(0.04f, 0.3f, 0.72f));
            }
            s.Tube(_steel, At(-0.6f, 0.15f, -0.24f), At(0.6f, 0.15f, -0.24f), 0.15f, 22);      // drive roller: the stripes
            s.Tube(_steel, At(-0.6f, 0.055f, 0.33f), At(0.6f, 0.055f, 0.33f), 0.05f, 14);
            s.Tube(_dark, At(-0.6f, 0.13f, 0.12f), At(0.6f, 0.13f, 0.12f), 0.05f, 10);
            for (int i = 0; i < 8; i++)
            {
                Quaternion q = Quaternion.Euler(i * 45f, 0f, 0f);
                s.Box(_steel, At(0f, 0.13f, 0.12f) + q * new Vector3(0f, 0.085f, 0f), new Vector3(1.18f, 0.07f, 0.012f), q);
            }
            s.Box(_roof, At(0f, 0.37f, -0.12f), new Vector3(1.26f, 0.06f, 0.42f));
            s.Box(_roof, At(0f, 0.31f, 0.55f), new Vector3(1.16f, 0.34f, 0.04f));               // grass box in front
            s.Box(_roof, At(0f, 0.15f, 0.42f), new Vector3(1.16f, 0.03f, 0.3f));
            foreach (float x in new[] { -0.57f, 0.57f })
            {
                s.Box(_roof, At(x, 0.31f, 0.42f), new Vector3(0.03f, 0.34f, 0.3f));
            }
            s.Box(_dark, At(0.05f, 0.52f, -0.12f), new Vector3(0.42f, 0.26f, 0.34f));            // engine and tank
            s.Tube(_steel, At(0.3f, 0.5f, -0.05f), At(0.42f, 0.5f, 0.02f), 0.04f, 10);
            s.Box(_fuel, At(-0.3f, 0.5f, -0.12f), new Vector3(0.22f, 0.2f, 0.3f));
            foreach (float x in new[] { -0.34f, 0.34f })
            {
                s.Tube(_steel, At(x, 0.4f, -0.28f), At(x, 1.02f, -0.62f), 0.018f, 10);
            }
            s.Tube(_steel, At(-0.42f, 1.02f, -0.62f), At(0.42f, 1.02f, -0.62f), 0.018f, 10);
            foreach (float x in new[] { -1f, 1f })
            {
                s.Tube(_dark, At(x * 0.28f, 1.02f, -0.62f), At(x * 0.43f, 1.02f, -0.62f), 0.026f, 10);
            }
            s.Box(_dark, At(0f, 1.0f, -0.6f), new Vector3(0.2f, 0.09f, 0.06f));
            return s;
        }

        /// <summary>Tripod with a riser and a hose coupling, 0.42 m high; the turning arm is its own part.</summary>
        private static Shape SprinklerBody()
        {
            var s = new Shape();
            for (int i = 0; i < 3; i++)
            {
                Vector3 foot = Quaternion.Euler(0f, i * 120f, 0f) * new Vector3(0f, 0.01f, 0.26f);
                s.Tube(_steel, foot, new Vector3(0f, 0.27f, 0f), 0.012f, 8);
                s.Box(_dark, foot, new Vector3(0.05f, 0.02f, 0.05f));
            }
            s.Tube(_roof, new Vector3(0f, 0.18f, 0f), new Vector3(0f, 0.41f, 0f), 0.024f, 12);
            s.Tube(_fuel, new Vector3(0f, 0.2f, 0f), new Vector3(0.1f, 0.17f, 0f), 0.018f, 10);
            return s;
        }

        private static Shape SprinklerHead()
        {
            var s = new Shape();
            s.Tube(_dark, new Vector3(0f, -0.02f, 0f), new Vector3(0f, 0.045f, 0f), 0.034f, 12);
            Vector3 up = Quaternion.Euler(-35f, 0f, 0f) * new Vector3(0f, 0f, 0.17f);
            s.Tube(_fuel, Vector3.zero, up, 0.015f, 10, 0.009f);
            s.Tube(_fuel, Vector3.zero, new Vector3(-up.x, up.y * 0.7f, -up.z * 0.7f), 0.013f, 10, 0.008f);
            return s;
        }

        /// <summary>Red fuel drum with a hand pump on a pallet, a jerrycan beside it; front is -Z.</summary>
        private static Shape FuelPoint()
        {
            var s = new Shape();
            for (int i = 0; i < 4; i++)
            {
                s.Box(_wood, new Vector3(0f, 0.11f, -0.36f + i * 0.24f), new Vector3(1.3f, 0.04f, 0.17f));
            }
            foreach (float x in new[] { -0.55f, 0f, 0.55f })
            {
                s.Box(_wood, new Vector3(x, 0.045f, 0f), new Vector3(0.1f, 0.09f, 0.88f));
            }
            s.Tube(_fuel, new Vector3(-0.25f, 0.13f, 0f), new Vector3(-0.25f, 1.01f, 0f), 0.29f, 20);
            foreach (float y in new[] { 0.15f, 0.42f, 0.71f, 0.985f })
            {
                s.Tube(_fuel, new Vector3(-0.25f, y, 0f), new Vector3(-0.25f, y + 0.03f, 0f), 0.305f, 20);
            }
            s.Quad(_white, new Vector3(-0.42f, 0.5f, -0.312f), new Vector3(-0.08f, 0.5f, -0.312f), new Vector3(-0.08f, 0.68f, -0.312f), new Vector3(-0.42f, 0.68f, -0.312f));
            s.Tube(_steel, new Vector3(-0.17f, 1f, 0f), new Vector3(-0.17f, 1.32f, 0f), 0.028f, 10);
            s.Tube(_steel, new Vector3(-0.17f, 1.29f, 0f), new Vector3(-0.17f, 1.24f, -0.3f), 0.02f, 8);
            s.Tube(_dark, new Vector3(-0.17f, 1.33f, 0f), new Vector3(0.12f, 1.45f, 0f), 0.017f, 8);
            // Jerrycan
            s.Box(_fuel, new Vector3(0.38f, 0.33f, -0.1f), new Vector3(0.17f, 0.4f, 0.32f));
            s.Tube(_fuel, new Vector3(0.38f, 0.59f, -0.2f), new Vector3(0.38f, 0.59f, 0.02f), 0.015f, 8);
            s.Tube(_fuel, new Vector3(0.38f, 0.52f, -0.2f), new Vector3(0.38f, 0.59f, -0.2f), 0.015f, 8);
            s.Tube(_fuel, new Vector3(0.38f, 0.52f, 0.02f), new Vector3(0.38f, 0.59f, 0.02f), 0.015f, 8);
            s.Tube(_dark, new Vector3(0.38f, 0.52f, -0.23f), new Vector3(0.38f, 0.58f, -0.25f), 0.03f, 10);
            return s;
        }

        private static Shape Tree()
        {
            var s = new Shape();
            s.Tube(_bark, Vector3.zero, new Vector3(0.1f, 3f, 0f), 0.24f, 9, 0.13f);
            s.Blob(_leaf, new Vector3(0f, 4.6f, 0f), new Vector3(2.2f, 1.9f, 2.1f), 1);
            s.Blob(_leaf, new Vector3(1.2f, 3.9f, 0.5f), new Vector3(1.4f, 1.15f, 1.4f), 2);
            s.Blob(_leaf, new Vector3(-1.1f, 4.0f, -0.6f), new Vector3(1.5f, 1.2f, 1.4f), 3);
            s.Blob(_leaf, new Vector3(-0.2f, 6.1f, 0.3f), new Vector3(1.35f, 1.15f, 1.3f), 4);
            return s;
        }

        // ------------------------------------------------------------ materials

        private static void EnsureMaterials()
        {
            _white = Lit("M_PaintedWhite", new Color(0.90f, 0.89f, 0.85f), 0.45f, 0f);
            _steel = Lit("M_Galvanized", new Color(0.56f, 0.58f, 0.58f), 0.42f, 0.6f);
            _concrete = Lit("M_Concrete", new Color(0.62f, 0.60f, 0.55f), 0.12f, 0f);
            _wood = Lit("M_WoodPainted", new Color(0.60f, 0.50f, 0.38f), 0.18f, 0f);
            _roof = Lit("M_SheetGreen", new Color(0.13f, 0.27f, 0.19f), 0.38f, 0f);
            _leaf = Windy(Lit("M_Leaf", new Color(0.34f, 0.48f, 0.18f), 0.08f, 0f), "_GK_WIND_LEAF");
            _bark = Lit("M_Bark", new Color(0.33f, 0.25f, 0.18f), 0.08f, 0f);
            _seat = Lit("M_SeatPlastic", new Color(0.17f, 0.36f, 0.24f), 0.4f, 0f);
            _flag = Windy(Lit("M_FlagOrange", new Color(0.91f, 0.47f, 0.16f), 0.15f, 0f), "_GK_WIND_FLAG");
            _lamp = Lit("M_FloodlightGlass", new Color(0.85f, 0.88f, 0.88f), 0.75f, 0f);
            _dark = Lit("M_DarkPlastic", new Color(0.16f, 0.17f, 0.17f), 0.35f, 0f);
            _soil = Lit("M_Soil", new Color(0.29f, 0.20f, 0.13f), 0.05f, 0f);
            _cone = Lit("M_ConeOrange", new Color(0.91f, 0.47f, 0.16f), 0.3f, 0f);
            _fuel = Lit("M_FuelRed", new Color(0.62f, 0.13f, 0.09f), 0.42f, 0f);
            _ads = Lit("M_AdBoards", new Color(0.76f, 0.76f, 0.76f), 0.12f, 0f);
            EnsureAdAtlasImport();
            _ads.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(AdAtlasPath));
            // Repeat = 1 m on the UVs.
            _net = Windy(Wire("M_GoalNet", new Color(0.82f, 0.83f, 0.82f, 0.85f), WireTexture("T_GoalNet_Albedo", 8, 0.055f, false)), "_GK_WIND_NET");
            _chain = Wire("M_ChainLink", new Color(0.40f, 0.42f, 0.40f, 0.9f), WireTexture("T_ChainLink_Albedo", 8, 0.075f, true));
        }

        /// <summary>Boards are small on screen and seen at an angle: sharp mips, no block noise in the lettering.</summary>
        private static void EnsureAdAtlasImport()
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(AdAtlasPath);
            if (importer.anisoLevel == 16 && importer.mipmapFilter == TextureImporterMipFilter.KaiserFilter)
            {
                return;
            }
            importer.anisoLevel = 16;
            importer.filterMode = FilterMode.Trilinear;
            importer.mipmapFilter = TextureImporterMipFilter.KaiserFilter;
            importer.mipMapBias = -0.5f;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            importer.SaveAndReimport();
        }

        private static Material Lit(string name, Color color, float smoothness, float metallic)
        {
            string path = $"{MaterialsDir}/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                material.SetColor("_BaseColor", color);
                material.SetFloat("_Smoothness", smoothness);
                material.SetFloat("_Metallic", metallic);
                AssetDatabase.CreateAsset(material, path);
            }
            return material;
        }

        /// <summary>
        /// Same material, moved by the wind (M.10b): PropWind keeps every URP Lit
        /// property; the keyword picks the kind of motion.
        /// </summary>
        private static Material Windy(Material material, string kind)
        {
            Shader wind = Shader.Find(WindShaderName);
            if (wind == null)
            {
                throw new System.InvalidOperationException($"Shader '{WindShaderName}' not found.");
            }
            int queue = material.renderQueue;
            material.shader = wind;
            material.renderQueue = queue;
            material.EnableKeyword(kind);
            EditorUtility.SetDirty(material);
            return material;
        }

        private static Material Wire(string name, Color color, Texture2D texture)
        {
            Material material = Lit(name, color, 0.2f, 0f);
            material.SetTexture("_BaseMap", texture);
            material.SetColor("_BaseColor", color);
            // Blended, not clipped: the mips average the wire coverage, so the
            // mesh thins out with distance instead of closing into a wall.
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", 0f);
            // URP adds preserved specular in the holes too: the whole mesh turned
            // into a pale sheet of sky reflection in front of the scenery.
            material.SetFloat("_BlendModePreserveSpecular", 0f);
            material.SetFloat("_SpecularHighlights", 0f);
            material.SetFloat("_EnvironmentReflections", 0f);
            material.SetFloat("_Smoothness", 0f);
            material.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            material.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            material.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            material.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_ZWrite", 0f);
            material.SetFloat("_Cull", 0f);
            material.SetFloat("_AlphaClip", 0f);
            material.SetFloat("_AlphaToMask", 0f);
            material.DisableKeyword("_ALPHATEST_ON");
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.SetOverrideTag("RenderType", "Transparent");
            material.SetShaderPassEnabled("DepthOnly", false);
            material.SetShaderPassEnabled("DepthNormals", false);
            material.SetShaderPassEnabled("ShadowCaster", false);
            material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>1 m tile of wire mesh; <paramref name="diagonal"/> = chain link, else square net.</summary>
        private static Texture2D WireTexture(string name, int cells, float wire, bool diagonal)
        {
            string path = $"{ModelsDir}/{name}.png";
            if (!File.Exists(path))
            {
                const int size = 512;
                var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
                var pixels = new Color32[size * size];
                for (int y = 0; y < size; y++)
                {
                    for (int x = 0; x < size; x++)
                    {
                        float u = (x + 0.5f) / size * cells;
                        float v = (y + 0.5f) / size * cells;
                        float a = diagonal ? u + v : u;
                        float b = diagonal ? u - v : v;
                        float da = Mathf.Abs(Mathf.Repeat(a, 1f) - 0.5f);
                        float db = Mathf.Abs(Mathf.Repeat(b, 1f) - 0.5f);
                        float edge = Mathf.Min(0.5f - da, 0.5f - db);
                        float alpha = Mathf.Clamp01((wire * 0.5f - edge) * size / cells + 0.5f);
                        pixels[y * size + x] = new Color32(255, 255, 255, (byte)(alpha * 255f));
                    }
                }
                texture.SetPixels32(pixels);
                File.WriteAllBytes(path, texture.EncodeToPNG());
                Object.DestroyImmediate(texture);
                AssetDatabase.ImportAsset(path);
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                importer.alphaIsTransparency = true;
                importer.anisoLevel = 8;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        // --------------------------------------------------------------- assets

        private static (Mesh mesh, Material[] materials) SaveMesh(string name, Shape shape)
        {
            string path = $"{ModelsDir}/{name}.asset";
            Mesh built = shape.ToMesh(name, out Material[] materials);
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing == null)
            {
                AssetDatabase.CreateAsset(built, path);
                return (built, materials);
            }
            EditorUtility.CopySerialized(built, existing);
            Object.DestroyImmediate(built);
            return (existing, materials);
        }

        private static GameObject SavePlaceholder(string name, Shape shape)
        {
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabsDir}/{name}.prefab");
            return existing != null ? existing : SavePrefab(name, SaveMesh(name, shape), true);
        }

        private static GameObject SavePrefab(string name, (Mesh mesh, Material[] materials) part, bool castShadows)
        {
            var go = new GameObject(name);
            try
            {
                go.AddComponent<MeshFilter>().sharedMesh = part.mesh;
                var renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterials = part.materials;
                renderer.shadowCastingMode = castShadows
                    ? UnityEngine.Rendering.ShadowCastingMode.On
                    : UnityEngine.Rendering.ShadowCastingMode.Off;
                return PrefabUtility.SaveAsPrefabAsset(go, $"{PrefabsDir}/{name}.prefab");
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        /// <summary>Tiny mesh assembler: one submesh per material.</summary>
        private sealed class Shape
        {
            private readonly List<Vector3> _vertices = new List<Vector3>();
            private readonly List<Vector3> _normals = new List<Vector3>();
            private readonly List<Vector2> _uvs = new List<Vector2>();
            private readonly List<Color32> _colors = new List<Color32>(); // R: wind weight
            private readonly List<Material> _materials = new List<Material>();
            private readonly List<List<int>> _triangles = new List<List<int>>();

            private List<int> Submesh(Material material)
            {
                int index = _materials.IndexOf(material);
                if (index < 0)
                {
                    index = _materials.Count;
                    _materials.Add(material);
                    _triangles.Add(new List<int>());
                }
                return _triangles[index];
            }

            private int Add(Vector3 position, Vector3 normal, Vector2 uv, float wind = 1f)
            {
                _colors.Add(new Color32((byte)Mathf.RoundToInt(Mathf.Clamp01(wind) * 255f), 255, 255, 255));
                _vertices.Add(position);
                _normals.Add(normal);
                _uvs.Add(uv);
                return _vertices.Count - 1;
            }

            public void Quad(Material material, Vector3 a, Vector3 b, Vector3 c, Vector3 d) =>
                Quad(material, a, b, c, d, Vector2.zero, Vector2.right, Vector2.one, Vector2.up);

            /// <summary>
            /// Corners bottom-left, bottom-right, top-right, top-left as seen
            /// from the front; c may equal d for a triangle.
            /// </summary>
            public void Quad(Material material, Vector3 a, Vector3 b, Vector3 c, Vector3 d,
                Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud)
            {
                Vector3 normal = Vector3.Cross(d - a, b - a).normalized;
                int i = Add(a, normal, ua);
                Add(b, normal, ub);
                Add(c, normal, uc);
                Add(d, normal, ud);
                Submesh(material).AddRange(new[] { i, i + 3, i + 1, i + 1, i + 3, i + 2 });
            }

            /// <summary>Quad cut into cells so the wind can bend it; wind(u, v) is the weight.</summary>
            public void Cloth(Material material, int columns, int rows, System.Func<float, float, float> wind,
                Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud)
            {
                Vector3 normal = Vector3.Cross(d - a, b - a).normalized;
                List<int> triangles = Submesh(material);
                int first = _vertices.Count;
                for (int y = 0; y <= rows; y++)
                {
                    float v = y / (float)rows;
                    for (int x = 0; x <= columns; x++)
                    {
                        float u = x / (float)columns;
                        Add(Vector3.Lerp(Vector3.Lerp(a, b, u), Vector3.Lerp(d, c, u), v), normal,
                            Vector2.Lerp(Vector2.Lerp(ua, ub, u), Vector2.Lerp(ud, uc, u), v), wind(u, v));
                    }
                }
                for (int y = 0; y < rows; y++)
                {
                    for (int x = 0; x < columns; x++)
                    {
                        int k = first + y * (columns + 1) + x;
                        int above = k + columns + 1;
                        triangles.AddRange(new[] { k, above, k + 1, k + 1, above, above + 1 });
                    }
                }
            }

            public void Box(Material material, Vector3 centre, Vector3 size) => Box(material, centre, size, Quaternion.identity);

            public void Box(Material material, Vector3 centre, Vector3 size, Quaternion rotation)
            {
                Vector3 h = size * 0.5f;
                Vector3 P(float x, float y, float z) => centre + rotation * new Vector3(x * h.x, y * h.y, z * h.z);
                Quad(material, P(-1, -1, -1), P(1, -1, -1), P(1, 1, -1), P(-1, 1, -1));
                Quad(material, P(1, -1, 1), P(-1, -1, 1), P(-1, 1, 1), P(1, 1, 1));
                Quad(material, P(1, -1, -1), P(1, -1, 1), P(1, 1, 1), P(1, 1, -1));
                Quad(material, P(-1, -1, 1), P(-1, -1, -1), P(-1, 1, -1), P(-1, 1, 1));
                Quad(material, P(-1, 1, -1), P(1, 1, -1), P(1, 1, 1), P(-1, 1, 1));
                Quad(material, P(-1, -1, 1), P(1, -1, 1), P(1, -1, -1), P(-1, -1, -1));
            }

            public void Tube(Material material, Vector3 from, Vector3 to, float radius, int sides, float endRadius = -1f)
            {
                if (endRadius < 0f)
                {
                    endRadius = radius;
                }
                Quaternion q = Quaternion.FromToRotation(Vector3.up, (to - from).normalized);
                List<int> triangles = Submesh(material);
                int first = _vertices.Count;
                for (int i = 0; i <= sides; i++)
                {
                    float angle = i / (float)sides * Mathf.PI * 2f;
                    Vector3 n = q * new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                    Add(from + n * radius, n, new Vector2(i / (float)sides, 0f));
                    Add(to + n * endRadius, n, new Vector2(i / (float)sides, 1f));
                }
                for (int i = 0; i < sides; i++)
                {
                    int k = first + i * 2;
                    triangles.AddRange(new[] { k, k + 1, k + 2, k + 2, k + 1, k + 3 });
                }
                // End cap (the start normally stands on something).
                Vector3 axis = q * Vector3.up;
                int centre = Add(to, axis, Vector2.zero);
                for (int i = 0; i <= sides; i++)
                {
                    float angle = i / (float)sides * Mathf.PI * 2f;
                    Add(to + q * new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * endRadius, axis, Vector2.zero);
                }
                for (int i = 0; i < sides; i++)
                {
                    triangles.AddRange(new[] { centre, centre + i + 2, centre + i + 1 });
                }
            }

            /// <summary>Lumpy sphere for foliage: 12 x 8 rings, smooth normals.</summary>
            public void Blob(Material material, Vector3 centre, Vector3 radii, int seed)
            {
                const int around = 14, rings = 9;
                List<int> triangles = Submesh(material);
                int first = _vertices.Count;
                for (int y = 0; y <= rings; y++)
                {
                    float polar = y / (float)rings * Mathf.PI;
                    for (int x = 0; x <= around; x++)
                    {
                        float angle = x % around / (float)around * Mathf.PI * 2f;
                        var n = new Vector3(Mathf.Sin(polar) * Mathf.Cos(angle), Mathf.Cos(polar), Mathf.Sin(polar) * Mathf.Sin(angle));
                        float lump = 0.86f + 0.3f * Mathf.PerlinNoise(n.x * 1.9f + seed * 7.3f + 10f, (n.y + n.z * 0.7f) * 1.9f + seed * 3.1f + 10f);
                        Vector3 p = Vector3.Scale(n, radii) * lump;
                        var normal = new Vector3(n.x / radii.x, n.y / radii.y, n.z / radii.z);
                        Add(centre + p, normal.normalized, Vector2.zero);
                    }
                }
                for (int y = 0; y < rings; y++)
                {
                    for (int x = 0; x < around; x++)
                    {
                        int k = first + y * (around + 1) + x;
                        int below = k + around + 1;
                        triangles.AddRange(new[] { k, k + 1, below, below, k + 1, below + 1 });
                    }
                }
            }

            public Mesh ToMesh(string name, out Material[] materials)
            {
                var mesh = new Mesh { name = name };
                mesh.SetVertices(_vertices);
                mesh.SetNormals(_normals);
                mesh.SetUVs(0, _uvs);
                mesh.SetColors(_colors);
                mesh.subMeshCount = _triangles.Count;
                for (int i = 0; i < _triangles.Count; i++)
                {
                    mesh.SetTriangles(_triangles[i], i);
                }
                mesh.RecalculateBounds();
                materials = _materials.ToArray();
                return mesh;
            }
        }
    }
}
