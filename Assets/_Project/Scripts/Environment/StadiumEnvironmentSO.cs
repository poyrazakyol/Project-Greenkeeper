using UnityEngine;

namespace Greenkeeper.Gameplay
{
    /// <summary>
    /// Surroundings data (M.10a): the prop prefabs and the two career-tier
    /// sets. SM_ToolShed, SM_Dugout, SM_Stand_Small and SM_Tree_A are
    /// placeholders — the final model goes into the same prefab.
    /// </summary>
    [CreateAssetMenu(menuName = "Greenkeeper/Stadium Environment", fileName = "StadiumEnvironment_New")]
    public sealed class StadiumEnvironmentSO : ScriptableObject
    {
        [Header("Prefabs (pivot on the ground, front +Z, no colliders)")]
        public GameObject goal;
        public GameObject cornerFlag;
        public GameObject fencePanel;
        public GameObject adBoard;
        public GameObject floodlightPole;
        public GameObject toolShed;
        public GameObject dugout;
        public GameObject stand;
        public GameObject tree;

        [Tooltip("Lamp material on the pole; the runtime swaps in one glowing instance.")]
        public Material floodlightGlass;

        [Tooltip("Multiplies the tree materials; the placement variant picks one.")]
        public Color[] treeTints =
        {
            Color.white, new Color(0.80f, 0.88f, 0.80f), new Color(1.02f, 0.96f, 0.82f), new Color(0.70f, 0.80f, 0.90f), new Color(0.94f, 1.00f, 0.88f)
        };

        [Header("Ad boards (one mesh per ad; the placement variant picks one)")]
        public Mesh[] adBoardMeshes;

        [Header("Footprints used by the layout")]
        public StadiumPropSizes sizes = new StadiumPropSizes
        {
            boardWidthM = 4f, fencePanelM = 3f, dugoutWidthM = 5f, shedWidthM = 4f, standWidthM = 10f, poleModelHeightM = 10f,
            treeCrownCentreM = 4.7f, treeCrownRadiusM = 2.3f, treeCrownHalfHeightM = 2.4f, standHeightM = 3.2f, standDepthM = 4.25f,
            boardGapM = 0.6f, dugoutGapM = 1.6f, shedGapM = 2.6f, standGapM = 6f
        };

        [Header("Tier 1 — modest amateur ground")]
        public StadiumTierLayout tier1 = new StadiumTierLayout
        {
            boardsPerEnd = 4, boardsFarSide = 5, boardsDugoutSide = 4, fenceGapM = 5f,
            poleCount = 2, poleHeightM = 9f, standBlocks = 0, treeCount = 64, treeBeltM = 30f
        };

        [Header("Tier 2 — developed ground")]
        public StadiumTierLayout tier2 = new StadiumTierLayout
        {
            boardsPerEnd = 16, boardsFarSide = 24, boardsDugoutSide = 24, fenceGapM = 13f,
            poleCount = 4, poleHeightM = 20f, standBlocks = 6, treeCount = 48, treeBeltM = 34f
        };

        public uint seed = 77;

        public StadiumTierLayout TierLayout(int tier) => tier >= 2 ? tier2 : tier1;

        public GameObject Prefab(StadiumPropKind kind)
        {
            switch (kind)
            {
                case StadiumPropKind.Goal: return goal;
                case StadiumPropKind.CornerFlag: return cornerFlag;
                case StadiumPropKind.FencePanel: return fencePanel;
                case StadiumPropKind.AdBoard: return adBoard;
                case StadiumPropKind.FloodlightPole: return floodlightPole;
                case StadiumPropKind.ToolShed: return toolShed;
                case StadiumPropKind.Dugout: return dugout;
                case StadiumPropKind.Stand: return stand;
                default: return tree;
            }
        }
    }
}
