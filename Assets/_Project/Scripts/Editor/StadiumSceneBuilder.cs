using Greenkeeper.Core;
using Greenkeeper.Core.Events;
using Greenkeeper.Debugging;
using Greenkeeper.Gameplay;
using Greenkeeper.Pitch;
using Greenkeeper.Tools;
using Greenkeeper.UI;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace Greenkeeper.EditorTools
{
    /// <summary>
    /// Builds the generated project assets from code: ground material, stadium
    /// definition, Player prefab, Boot and Stadium scenes, and the build scene
    /// list. Cumulative across blocks (F0.1: scenes + player; F0.2: pitch grid
    /// host + F1 overlay). Idempotent — assets are regenerated in place and
    /// existing SO asset values are preserved.
    /// </summary>
    public static class StadiumSceneBuilder
    {
        private const string ScenesDir = "Assets/_Project/Scenes";
        private const string PrefabsDir = "Assets/_Project/Prefabs";
        private const string ArtDir = "Assets/_Project/Art";
        private const string GroundMaterialPath = ArtDir + "/Pitch_Ground.mat";
        private const string PlayerPrefabPath = PrefabsDir + "/Player.prefab";
        private const string PipelineAssetPath = "Assets/_Project/Settings/PC_RPAsset.asset";
        private const string MainRendererPath = "Assets/_Project/Settings/PC_Renderer.asset";
        private const string PlainRendererPath = "Assets/_Project/Settings/PC_Renderer_NoSSAO.asset";
        private const string InputActionsPath = "Assets/_Project/Settings/Greenkeeper.inputactions";
        public const string StadiumDefinitionPath = "Assets/_Project/Data/Stadium_Default.asset";
        private const string BrushShaderPath = "Assets/_Project/Shaders/PitchBrush.shader";
        private const string GrassSettingsPath = "Assets/_Project/Data/GrassRender_Default.asset";
        private const string GrassShaderPath = "Assets/_Project/Shaders/GrassBlade.shader";
        private const string GroundShaderPath = "Assets/_Project/Shaders/PitchGround.shader";
        public const string MowerDefinitionPath = "Assets/_Project/Data/Tool_PushMower.asset";
        public const string LinerDefinitionPath = "Assets/_Project/Data/Tool_PushLiner.asset";
        public const string HoseDefinitionPath = "Assets/_Project/Data/Tool_PushHose.asset";
        public const string LineLayoutPath = "Assets/_Project/Data/LineLayout_Default.asset";
        private const string ChannelsDir = "Assets/_Project/Data/Channels";
        private const string MowProgressChannelPath = ChannelsDir + "/OnMowProgress.asset";
        private const string CameraNoisePath = "Assets/_Project/Data/CameraNoise_FP.asset";
        private const string GrowthProfilePath = "Assets/_Project/Data/GrassGrowth_Default.asset";
        private const string DayEndedChannelPath = ChannelsDir + "/OnDayEnded.asset";
        private const string LineGuidanceChannelPath = ChannelsDir + "/OnLineGuidanceChanged.asset";

        // Inspection + report card (M.4). Public: asset tests load the same paths.
        public const string LeagueTier1Path = "Assets/_Project/Data/League_Tier1_Amateur.asset";
        public const string LeagueTier2Path = "Assets/_Project/Data/League_Tier2_ThirdLeague.asset";
        public const string InspectionItemPathPrefix = "Assets/_Project/Data/InspectionItem_";
        public const string InspectionChannelPath = ChannelsDir + "/OnInspectionCompleted.asset";
        public const string UiModalChannelPath = ChannelsDir + "/OnUiModalChanged.asset";
        public const string UiDir = "Assets/_Project/UI";
        public const string PanelSettingsPath = UiDir + "/UI_PanelSettings.asset";
        public const string ThemePath = UiDir + "/UI_DefaultTheme.tss";
        public const string ReportCardUxmlPath = UiDir + "/ReportCard.uxml";

        // Contract + match day (M.5a). Public: asset tests load the same paths.
        public const string ContractTier1Path = "Assets/_Project/Data/Contract_Tier1_Amateur.asset";
        public const string SeasonCalendarPath = "Assets/_Project/Data/SeasonCalendar_Default.asset";
        public const string MatchDamageProfilePath = "Assets/_Project/Data/MatchDamage_Default.asset";
        public const string ContractOfferedChannelPath = ChannelsDir + "/OnContractOffered.asset";
        public const string ContractAcceptedChannelPath = ChannelsDir + "/OnContractAccepted.asset";
        public const string MatchFinishedChannelPath = ChannelsDir + "/OnMatchFinished.asset";
        public const string ContractPanelUxmlPath = UiDir + "/ContractPanel.uxml";

        // Economy, promotion, shop (M.5b). Public: asset tests load the same paths.
        public const string ContractTier2Path = "Assets/_Project/Data/Contract_Tier2_ThirdLeague.asset";
        public const string ShopCatalogPath = "Assets/_Project/Data/ShopCatalog_Default.asset";
        public const string MowerDefinitionAssetPath = MowerDefinitionPath;
        public const string LinerDefinitionAssetPath = LinerDefinitionPath;
        public const string HoseDefinitionAssetPath = HoseDefinitionPath;
        public const string MowerProDefinitionPath = "Assets/_Project/Data/Tool_PushMower_Pro.asset";
        public const string LinerProDefinitionPath = "Assets/_Project/Data/Tool_PushLiner_Pro.asset";
        public const string HoseProDefinitionPath = "Assets/_Project/Data/Tool_PushHose_Pro.asset";

        // Repair (M.6). Public: asset tests load the same path.
        public const string RepairDefinitionPath = "Assets/_Project/Data/Tool_DivotFork.asset";
        public const string GrowthProfileAssetPath = GrowthProfilePath;
        public const string RepairProgressChannelPath = ChannelsDir + "/OnRepairProgress.asset";
        public const string RepairBurstMaterialPath = "Assets/_Project/Art/Materials/M_RepairBurst.mat";

        // Work effects (M.10b). Public: asset tests load the same paths.
        public const string WaterFxMaterialPath = "Assets/_Project/Art/Materials/M_WaterFx.mat";
        public const string WorkFxSettingsPath = "Assets/_Project/Data/WorkFx_Default.asset";

        // Balance + day indicator (M.8.5a). Public: asset tests load the same paths.
        public const string DayStatusChannelPath = ChannelsDir + "/OnDayStatus.asset";
        public const string DayConditionsChannelPath = ChannelsDir + "/OnDayConditions.asset"; // M.10d
        public const string MowerCutChannelPath = ChannelsDir + "/OnMowerCutChanged.asset";
        public const string ToolReadoutChannelPath = ChannelsDir + "/OnToolReadout.asset"; // M.10b
        public const string PitchViewChannelPath = ChannelsDir + "/OnPitchView.asset"; // M.10b
        public const string EndDayHoldChannelPath = ChannelsDir + "/OnEndDayHold.asset"; // M.10b
        public const string RespawnHoldChannelPath = ChannelsDir + "/OnRespawnHold.asset"; // M.10b
        // Season end (M.8.5b). Public: asset tests load the same paths.
        public const string SeasonCompletedChannelPath = ChannelsDir + "/OnSeasonCompleted.asset";
        public const string SeasonScreenClosedChannelPath = ChannelsDir + "/OnSeasonScreenClosed.asset";
        public const string SeasonCompleteUxmlPath = UiDir + "/SeasonComplete.uxml";

        /// <summary>
        /// Runtime shaders created only via Shader.Find (no material or field
        /// references them), so a player build strips them unless they are in
        /// GraphicsSettings' Always Included Shaders (M.6 polish).
        /// </summary>
        public static readonly string[] AlwaysIncludedProjectShaders =
        {
            "Greenkeeper/PitchPaintFade",
            "Greenkeeper/PitchMoistureSync",
            "Greenkeeper/PitchDamageSync",
            "Greenkeeper/PitchChannelRestore",
        };
        // Save/load (M.8a). Public: asset tests load the same paths.
        public const string SaveRegistryPath = "Assets/_Project/Data/SaveRegistry_Default.asset";
        public const string SaveRequestedChannelPath = ChannelsDir + "/OnSaveRequested.asset";
        public const string SaveCompletedChannelPath = ChannelsDir + "/OnSaveCompleted.asset";

        // Menus + settings (M.8b). Public: asset tests load the same paths.
        public const string SettingsDefinitionPath = "Assets/_Project/Data/Settings_Default.asset";
        public const string SettingsChannelPath = ChannelsDir + "/OnSettingsChanged.asset";
        public const string MainMenuUxmlPath = UiDir + "/MainMenu.uxml";
        public const string PauseMenuUxmlPath = UiDir + "/PauseMenu.uxml";
        public const string SettingsPanelUxmlPath = UiDir + "/SettingsPanel.uxml";
        public const string ConfirmDialogUxmlPath = UiDir + "/ConfirmDialog.uxml";
        public const string BootScenePath = "Assets/_Project/Scenes/Boot.unity";
        public const string MainMenuScenePath = "Assets/_Project/Scenes/MainMenu.unity";
        public const string StadiumScenePath = "Assets/_Project/Scenes/Stadium.unity";

        /// <summary>Build order (M.8b): Boot → MainMenu → Stadium.</summary>
        public static readonly string[] BuildScenePaths = { BootScenePath, MainMenuScenePath, StadiumScenePath };

        public const string EconomyChannelPath = ChannelsDir + "/OnEconomyChanged.asset";
        public const string PurchaseRequestedChannelPath = ChannelsDir + "/OnPurchaseRequested.asset";
        public const string ToolUpgradedChannelPath = ChannelsDir + "/OnToolUpgraded.asset";
        public const string ShopUxmlPath = UiDir + "/Shop.uxml";
        public const string HudUxmlPath = UiDir + "/Hud.uxml";
        /// <summary>M.9-UI: morning summary note (was OnGUI).</summary>
        public const string MorningSummaryUxmlPath = UiDir + "/MorningSummary.uxml";
        /// <summary>M.9-UI stamp sound slot: wired only when the file exists (silent otherwise).</summary>
        public const string StampSfxPath = "Assets/_Project/Audio/SFX_Stamp.wav";
        // Sound slots of M.10d: .wav or .ogg; wired when the file is there, silent until then.
        public const string RefuelSfxName = "SFX_Refuel";
        public const string SprinklerSfxName = "SFX_Sprinkler_Loop";
        public const string RainSfxName = "AMB_Rain_Loop";
        public const string MowerPrefabPath = PrefabsDir + "/PF_PushMower.prefab";
        public const string MowerProPrefabPath = PrefabsDir + "/PF_PushMowerPro.prefab";
        public const string MowerMaterialPath = ArtDir + "/Materials/M_PushMower.mat";
        public const string MowerProMaterialPath = ArtDir + "/Materials/M_PushMowerPro.mat";
        public const string MowerAlbedoPath = ArtDir + "/Models/Tools/T_PushMower_Albedo.jpg";
        public const string MowerProAlbedoPath = ArtDir + "/Models/Tools/T_PushMowerPro_Albedo.png";

        /// <summary>Mower Pro: model X scale so the body (~0.55 m → ~0.65 m) matches the wider cut (Poyraz, M.5b approval).</summary>
        public const float MowerProModelScaleX = 1.2f;
        public const float MowerProCutWidthM = 0.65f;

        /// <summary>
        /// Vertical FOV of the first-person camera. Set explicitly: the
        /// Cinemachine default (40) hid the held tool until ~30–38° look-down;
        /// at 60 the mower handle shows at ~20° (art/push-mower comparison).
        /// </summary>
        public const float FirstPersonFieldOfView = 60f;

        /// <summary>Lens setup for the first-person camera; applied when the camera is created.</summary>
        public static void ApplyFirstPersonLens(CinemachineCamera camera)
        {
            LensSettings lens = camera.Lens;
            lens.FieldOfView = FirstPersonFieldOfView;
            camera.Lens = lens;
        }

        [MenuItem("Greenkeeper/Build Stadium Scene")]
        public static void Build()
        {
            // GPU frame timings feed the F2 HUD (T1 measurement, TDD §13).
            PlayerSettings.enableFrameTimingStats = true;
            // Keep ticking when the Game view loses focus — otherwise time
            // appears frozen during playtesting (M.1 day clock investigation).
            PlayerSettings.runInBackground = true;

            Material groundMaterial = CreateOrUpdateGroundMaterial();
            EnsureStadiumDefinitionAsset();
            EnsureGrassSettingsAsset();
            EnsureToolAndChannelAssets();
            EnsureCameraNoiseAsset();
            EnsureInspectionAssets();
            EnsureMatchAssets();
            EnsureEconomyAssets();
            EnsureUiAssets();
            EnsureRendererWithoutAmbientOcclusion();
            EnsureRepairPolishAssets();
            ProgressionAssetsBuilder.Ensure();
            CreateIfMissing<DayStatusEventChannelSO>(DayStatusChannelPath);
            CreateIfMissing<DayConditionsEventChannelSO>(DayConditionsChannelPath);
            CreateIfMissing<MowerCutEventChannelSO>(MowerCutChannelPath);
            CreateIfMissing<ToolReadoutEventChannelSO>(ToolReadoutChannelPath);
            CreateIfMissing<BoolEventChannelSO>(PitchViewChannelPath);
            CreateIfMissing<FloatEventChannelSO>(EndDayHoldChannelPath);
            CreateIfMissing<FloatEventChannelSO>(RespawnHoldChannelPath);
            CreateIfMissing<SeasonCompletedEventChannelSO>(SeasonCompletedChannelPath);
            CreateIfMissing<BoolEventChannelSO>(SeasonScreenClosedChannelPath);
            EnsureSaveAssets();
            EnsureMenuAssets();
            StadiumPropBuilder.Ensure(); // M.10a surroundings
            LookAssetBuilder.Ensure();   // M.10a light, sky, post
            EnsureGrassTexture();
            EnsureToolContactShadows();
            EnsureAlwaysIncludedShaders();
            GameObject playerPrefab = CreatePlayerPrefab();
            CreateBootScene();
            CreateMainMenuScene();
            CreateStadiumScene(groundMaterial, playerPrefab);

            var buildScenes = new EditorBuildSettingsScene[BuildScenePaths.Length];
            for (int i = 0; i < BuildScenePaths.Length; i++)
            {
                buildScenes[i] = new EditorBuildSettingsScene(BuildScenePaths[i], true);
            }
            EditorBuildSettings.scenes = buildScenes;

            AssetDatabase.SaveAssets();
            UnityEngine.Debug.Log("[Greenkeeper] Stadium scene, prefab and build settings generated.");
        }

        private static void EnsureStadiumDefinitionAsset()
        {
            // Create-if-missing only: designer-tuned values in the asset are
            // never overwritten by the builder (data lives in the SO, TDD §1.2).
            Object main = AssetDatabase.LoadMainAssetAtPath(StadiumDefinitionPath);
            UnityEngine.Debug.Log("[Greenkeeper] Stadium definition probe: " +
                (main == null ? "not found" : $"type={main.GetType().FullName}"));

            if (AssetDatabase.LoadAssetAtPath<StadiumDefinitionSO>(StadiumDefinitionPath) == null)
            {
                AssetDatabase.CreateAsset(
                    ScriptableObject.CreateInstance<StadiumDefinitionSO>(), StadiumDefinitionPath);
                AssetDatabase.SaveAssets();
                AssetDatabase.ImportAsset(StadiumDefinitionPath);
                UnityEngine.Debug.Log("[Greenkeeper] Stadium definition created at " + StadiumDefinitionPath);
            }
        }

        private static void EnsureGrassSettingsAsset()
        {
            // Create-if-missing only, same policy as the stadium definition.
            if (AssetDatabase.LoadAssetAtPath<GrassRenderSettingsSO>(GrassSettingsPath) == null)
            {
                AssetDatabase.CreateAsset(
                    ScriptableObject.CreateInstance<GrassRenderSettingsSO>(), GrassSettingsPath);
                AssetDatabase.SaveAssets();
                AssetDatabase.ImportAsset(GrassSettingsPath);
                UnityEngine.Debug.Log("[Greenkeeper] Grass render settings created at " + GrassSettingsPath);
            }
        }

        private static void EnsureToolAndChannelAssets()
        {
            // Create-if-missing only, same policy as the stadium definition.
            if (AssetDatabase.LoadAssetAtPath<ToolDefinitionSO>(MowerDefinitionPath) == null)
            {
                AssetDatabase.CreateAsset(
                    ScriptableObject.CreateInstance<ToolDefinitionSO>(), MowerDefinitionPath);
                UnityEngine.Debug.Log("[Greenkeeper] Mower definition created at " + MowerDefinitionPath);
            }

            if (!AssetDatabase.IsValidFolder(ChannelsDir))
            {
                AssetDatabase.CreateFolder("Assets/_Project/Data", "Channels");
            }
            if (AssetDatabase.LoadAssetAtPath<FloatEventChannelSO>(MowProgressChannelPath) == null)
            {
                AssetDatabase.CreateAsset(
                    ScriptableObject.CreateInstance<FloatEventChannelSO>(), MowProgressChannelPath);
                UnityEngine.Debug.Log("[Greenkeeper] Mow progress channel created at " + MowProgressChannelPath);
            }
            if (AssetDatabase.LoadAssetAtPath<DayEndedEventChannelSO>(DayEndedChannelPath) == null)
            {
                AssetDatabase.CreateAsset(
                    ScriptableObject.CreateInstance<DayEndedEventChannelSO>(), DayEndedChannelPath);
                UnityEngine.Debug.Log("[Greenkeeper] Day ended channel created at " + DayEndedChannelPath);
            }
            if (AssetDatabase.LoadAssetAtPath<FloatEventChannelSO>(LineGuidanceChannelPath) == null)
            {
                AssetDatabase.CreateAsset(
                    ScriptableObject.CreateInstance<FloatEventChannelSO>(), LineGuidanceChannelPath);
                UnityEngine.Debug.Log("[Greenkeeper] Line guidance channel created at " + LineGuidanceChannelPath);
            }
            if (AssetDatabase.LoadAssetAtPath<GrassGrowthProfileSO>(GrowthProfilePath) == null)
            {
                AssetDatabase.CreateAsset(
                    ScriptableObject.CreateInstance<GrassGrowthProfileSO>(), GrowthProfilePath);
                UnityEngine.Debug.Log("[Greenkeeper] Grass growth profile created at " + GrowthProfilePath);
            }
            if (AssetDatabase.LoadAssetAtPath<LinerToolDefinitionSO>(LinerDefinitionPath) == null)
            {
                AssetDatabase.CreateAsset(
                    ScriptableObject.CreateInstance<LinerToolDefinitionSO>(), LinerDefinitionPath);
                UnityEngine.Debug.Log("[Greenkeeper] Liner definition created at " + LinerDefinitionPath);
            }
            if (AssetDatabase.LoadAssetAtPath<HoseToolDefinitionSO>(HoseDefinitionPath) == null)
            {
                AssetDatabase.CreateAsset(
                    ScriptableObject.CreateInstance<HoseToolDefinitionSO>(), HoseDefinitionPath);
                UnityEngine.Debug.Log("[Greenkeeper] Hose definition created at " + HoseDefinitionPath);
            }
            if (AssetDatabase.LoadAssetAtPath<RepairToolDefinitionSO>(RepairDefinitionPath) == null)
            {
                AssetDatabase.CreateAsset(
                    ScriptableObject.CreateInstance<RepairToolDefinitionSO>(), RepairDefinitionPath);
                UnityEngine.Debug.Log("[Greenkeeper] Divot fork definition created at " + RepairDefinitionPath);
            }
            if (AssetDatabase.LoadAssetAtPath<LineLayoutSO>(LineLayoutPath) == null)
            {
                var layout = ScriptableObject.CreateInstance<LineLayoutSO>();
                var serialized = new SerializedObject(layout);
                serialized.FindProperty("_stadium").objectReferenceValue =
                    AssetDatabase.LoadAssetAtPath<StadiumDefinitionSO>(StadiumDefinitionPath);
                serialized.ApplyModifiedPropertiesWithoutUndo();
                AssetDatabase.CreateAsset(layout, LineLayoutPath);
                UnityEngine.Debug.Log("[Greenkeeper] Line layout created at " + LineLayoutPath);
            }
            AssetDatabase.SaveAssets();
        }

        /// <summary>
        /// M.4 inspection data. Create-if-missing only: the values below are a
        /// one-time seed — after creation the assets are the authority and the
        /// builder never overwrites tuned values. Tier 1 = LeagueStandardSO
        /// field defaults; Tier 2 tightens every tolerance (TDD §5.3 table for
        /// height band / tolerance / line deviation, M.4 calibration for the
        /// rest — pinned by InspectionCalibrationTests).
        /// </summary>
        private static void EnsureInspectionAssets()
        {
            if (AssetDatabase.LoadAssetAtPath<LeagueStandardSO>(LeagueTier1Path) == null)
            {
                AssetDatabase.CreateAsset(ScriptableObject.CreateInstance<LeagueStandardSO>(), LeagueTier1Path);
                UnityEngine.Debug.Log("[Greenkeeper] League standard created at " + LeagueTier1Path);
            }
            if (AssetDatabase.LoadAssetAtPath<LeagueStandardSO>(LeagueTier2Path) == null)
            {
                var tier2 = ScriptableObject.CreateInstance<LeagueStandardSO>();
                tier2.leagueName = "3. Lig";
                tier2.tier = 2;
                tier2.grassHeightMinMm = 20f;
                tier2.grassHeightMaxMm = 35f;
                tier2.grassHeightToleranceMm = 5f;
                tier2.idealHeightMinMm = 22f;
                tier2.idealHeightMaxMm = 28f;
                tier2.lineDeviationMaxCm = 3f;
                tier2.lineCoverageFullCredit = 0.95f;
                tier2.lineFreshPaintFullCredit = 80f;
                tier2.moistureTargetMin = 40f;
                tier2.moistureTargetMax = 75f;
                tier2.moistureTolerance = 10f;
                tier2.damageCellThreshold = 30;
                tier2.damagedRatioForZero = 0.08f;
                tier2.weightGrassHeight = 0.35f;
                tier2.weightLines = 0.40f;
                tier2.weightMoisture = 0.15f;
                tier2.weightDamage = 0.10f;
                AssetDatabase.CreateAsset(tier2, LeagueTier2Path);
                UnityEngine.Debug.Log("[Greenkeeper] League standard created at " + LeagueTier2Path);
            }

            for (int k = 0; k < PitchInspection.ItemCount; k++)
            {
                EnsureInspectionItem((InspectionItemKind)k);
            }

            if (AssetDatabase.LoadAssetAtPath<GradeEventChannelSO>(InspectionChannelPath) == null)
            {
                AssetDatabase.CreateAsset(ScriptableObject.CreateInstance<GradeEventChannelSO>(), InspectionChannelPath);
                UnityEngine.Debug.Log("[Greenkeeper] Inspection channel created at " + InspectionChannelPath);
            }
            if (AssetDatabase.LoadAssetAtPath<BoolEventChannelSO>(UiModalChannelPath) == null)
            {
                AssetDatabase.CreateAsset(ScriptableObject.CreateInstance<BoolEventChannelSO>(), UiModalChannelPath);
                UnityEngine.Debug.Log("[Greenkeeper] UI modal channel created at " + UiModalChannelPath);
            }
            AssetDatabase.SaveAssets();
        }

        /// <summary>
        /// M.5a contract / calendar / match damage data + channels.
        /// Create-if-missing only (values are a one-time seed: SO field
        /// defaults; the assets are the authority afterwards).
        /// </summary>
        private static void EnsureMatchAssets()
        {
            CreateIfMissing<SeasonCalendarSO>(SeasonCalendarPath);
            CreateIfMissing<MatchDamageProfileSO>(MatchDamageProfilePath);
            if (AssetDatabase.LoadAssetAtPath<ContractSO>(ContractTier1Path) == null)
            {
                var contract = ScriptableObject.CreateInstance<ContractSO>();
                contract.clubName = "Yeşilvadi Amatör SK";
                contract.league = AssetDatabase.LoadAssetAtPath<LeagueStandardSO>(LeagueTier1Path);
                contract.calendar = AssetDatabase.LoadAssetAtPath<SeasonCalendarSO>(SeasonCalendarPath);
                if (contract.league == null || contract.calendar == null)
                {
                    throw new System.InvalidOperationException("Contract seed: league or calendar asset missing.");
                }
                AssetDatabase.CreateAsset(contract, ContractTier1Path);
                UnityEngine.Debug.Log("[Greenkeeper] Contract created at " + ContractTier1Path);
            }
            CreateIfMissing<ContractEventChannelSO>(ContractOfferedChannelPath);
            CreateIfMissing<ContractEventChannelSO>(ContractAcceptedChannelPath);
            CreateIfMissing<MatchFinishedEventChannelSO>(MatchFinishedChannelPath);
            AssetDatabase.SaveAssets();
        }

        /// <summary>
        /// M.6 polish: repair progress channel + the burst particle material
        /// (URP Particles/Unlit, vertex colour carries soil/grass tint). The
        /// material is a scene reference, so its shader ships in builds.
        /// </summary>
        private static void EnsureRepairPolishAssets()
        {
            CreateIfMissing<RepairProgressEventChannelSO>(RepairProgressChannelPath);
            if (AssetDatabase.LoadAssetAtPath<Material>(RepairBurstMaterialPath) == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
                if (shader == null)
                {
                    throw new System.InvalidOperationException("URP Particles/Unlit shader not found.");
                }
                var material = new Material(shader) { name = "M_RepairBurst" };
                material.SetColor("_BaseColor", Color.white);
                AssetDatabase.CreateAsset(material, RepairBurstMaterialPath);
                UnityEngine.Debug.Log("[Greenkeeper] Repair burst material created at " + RepairBurstMaterialPath);
            }

            // Work effects (M.10b): soft translucent dot for drops and mist.
            CreateIfMissing<WorkFxSettingsSO>(WorkFxSettingsPath);
            if (AssetDatabase.LoadAssetAtPath<Material>(WaterFxMaterialPath) == null)
            {
                var water = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")) { name = "M_WaterFx" };
                water.SetColor("_BaseColor", Color.white);
                water.SetTexture("_BaseMap", AssetDatabase.GetBuiltinExtraResource<Texture2D>("Default-Particle.psd"));
                water.SetFloat("_Surface", 1f);
                water.SetFloat("_Blend", 0f);
                water.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                water.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                water.SetFloat("_ZWrite", 0f);
                water.SetOverrideTag("RenderType", "Transparent");
                water.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                water.renderQueue = (int)RenderQueue.Transparent;
                AssetDatabase.CreateAsset(water, WaterFxMaterialPath);
            }
        }

        /// <summary>
        /// Adds the Shader.Find-only runtime shaders to GraphicsSettings'
        /// Always Included Shaders (idempotent). Guarded by
        /// ShaderBuildInclusionTests.
        /// </summary>
        public static void EnsureAlwaysIncludedShaders()
        {
            Object graphicsSettings = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset")[0];
            var serialized = new SerializedObject(graphicsSettings);
            SerializedProperty list = serialized.FindProperty("m_AlwaysIncludedShaders");
            bool changed = false;
            foreach (string shaderName in AlwaysIncludedProjectShaders)
            {
                Shader shader = Shader.Find(shaderName);
                if (shader == null)
                {
                    throw new System.InvalidOperationException($"Shader '{shaderName}' not found.");
                }
                bool present = false;
                for (int i = 0; i < list.arraySize; i++)
                {
                    if (list.GetArrayElementAtIndex(i).objectReferenceValue == shader)
                    {
                        present = true;
                        break;
                    }
                }
                if (!present)
                {
                    list.arraySize++;
                    list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = shader;
                    changed = true;
                }
            }
            if (changed)
            {
                serialized.ApplyModifiedPropertiesWithoutUndo();
                AssetDatabase.SaveAssets();
                UnityEngine.Debug.Log("[Greenkeeper] Always Included Shaders updated.");
            }
        }

        /// <summary>
        /// M.8a save data: the two save channels and the save registry. The
        /// registry lists every asset a save may name (stadium, contracts,
        /// all tool definitions incl. Pro); it is derived from the known
        /// asset paths, so it is refreshed on every build (unlike the tuning
        /// SOs, it holds no hand-edited values).
        /// </summary>
        public static void EnsureSaveAssets()
        {
            CreateIfMissing<SaveRequestEventChannelSO>(SaveRequestedChannelPath);
            CreateIfMissing<SaveCompletedEventChannelSO>(SaveCompletedChannelPath);

            var registry = AssetDatabase.LoadAssetAtPath<SaveRegistrySO>(SaveRegistryPath);
            if (registry == null)
            {
                registry = ScriptableObject.CreateInstance<SaveRegistrySO>();
                AssetDatabase.CreateAsset(registry, SaveRegistryPath);
                UnityEngine.Debug.Log("[Greenkeeper] Save registry created at " + SaveRegistryPath);
            }
            registry.stadium = LoadRequired<StadiumDefinitionSO>(StadiumDefinitionPath);
            registry.contracts = new[]
            {
                LoadRequired<ContractSO>(ContractTier1Path),
                LoadRequired<ContractSO>(ContractTier2Path)
            };
            registry.mowers = new[]
            {
                LoadRequired<ToolDefinitionSO>(MowerDefinitionPath),
                LoadRequired<ToolDefinitionSO>(MowerProDefinitionPath),
                LoadRequired<ToolDefinitionSO>(ProgressionAssetsBuilder.StadiumMowerPath)
            };
            registry.liners = new[]
            {
                LoadRequired<LinerToolDefinitionSO>(LinerDefinitionPath),
                LoadRequired<LinerToolDefinitionSO>(LinerProDefinitionPath),
                LoadRequired<LinerToolDefinitionSO>(ProgressionAssetsBuilder.LaserLinerPath)
            };
            registry.hoses = new[]
            {
                LoadRequired<HoseToolDefinitionSO>(HoseDefinitionPath),
                LoadRequired<HoseToolDefinitionSO>(HoseProDefinitionPath),
                LoadRequired<HoseToolDefinitionSO>(ProgressionAssetsBuilder.RainGunPath)
            };
            registry.repairTools = new[]
            {
                LoadRequired<RepairToolDefinitionSO>(RepairDefinitionPath),
                LoadRequired<RepairToolDefinitionSO>(ProgressionAssetsBuilder.WideForkPath)
            };
            registry.sprinklers = new[]
            {
                LoadRequired<SprinklerDefinitionSO>(ProgressionAssetsBuilder.SprinklerPairPath),
                LoadRequired<SprinklerDefinitionSO>(ProgressionAssetsBuilder.SprinklerFourPath)
            };
            EditorUtility.SetDirty(registry);
            AssetDatabase.SaveAssets();
        }

        /// <summary>M.8b: settings definition (FOV / sensitivity / volume ranges) and its channel.</summary>
        public static void EnsureMenuAssets()
        {
            CreateIfMissing<SettingsDefinitionSO>(SettingsDefinitionPath);
            CreateIfMissing<SettingsEventChannelSO>(SettingsChannelPath);
            // Keeps the asset's values and writes the fields added in M.10c.
            EditorUtility.SetDirty(LoadRequired<SettingsDefinitionSO>(SettingsDefinitionPath));
            AudioMixerBuilder.Ensure();
            AssetDatabase.SaveAssets();
        }

        /// <summary>
        /// MainMenu (M.8b): a camera (clear colour behind the UI, audio
        /// listener), the slot service, the volume applier and the menu
        /// document. Boot loads it; "Yeni Oyun" / "Devam Et" load the Stadium.
        /// </summary>
        private static void CreateMainMenuScene()
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var cameraGo = new GameObject("Main Camera");
            cameraGo.tag = "MainCamera";
            Camera camera = cameraGo.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.08f, 0.17f, 0.11f);
            cameraGo.AddComponent<AudioListener>();

            var settingsDefinition = LoadRequired<SettingsDefinitionSO>(SettingsDefinitionPath);
            var settingsChannel = LoadRequired<SettingsEventChannelSO>(SettingsChannelPath);

            SaveSlotService slot = new GameObject("SaveSlotService").AddComponent<SaveSlotService>();
            SetReference(slot, "_registry", LoadRequired<SaveRegistrySO>(SaveRegistryPath));

            CreateSettingsAppliers(settingsDefinition, settingsChannel);

            var menuGo = new GameObject("UI_MainMenu");
            UIDocument document = CreateDocument(menuGo, MainMenuUxmlPath, 0);
            MainMenuScreen menu = menuGo.AddComponent<MainMenuScreen>();
            SetReference(menu, "_document", document);
            SetReference(menu, "_slot", slot);
            SetReference(menu, "_settingsDefinition", settingsDefinition);
            SetReference(menu, "_settingsChannel", settingsChannel);
            SetReference(menu, "_actions", LoadRequired<InputActionAsset>(InputActionsPath));
            SetReference(menu, "_keys", menuGo.AddComponent<PanelKeyRouter>());

            EditorSceneManager.SaveScene(scene, MainMenuScenePath);
        }

        /// <summary>Window, UI size and sound in both scenes; the caller wires the rest.</summary>
        private static SettingsApplier CreateSettingsAppliers(SettingsDefinitionSO definition, SettingsEventChannelSO channel)
        {
            SettingsApplier applier = new GameObject("SettingsApplier").AddComponent<SettingsApplier>();
            SetReference(applier, "_definition", definition);
            SetReference(applier, "_settingsChannel", channel);
            SetReference(applier, "_panelSettings", LoadRequired<PanelSettings>(PanelSettingsPath));
            AudioSettingsApplier sound = applier.gameObject.AddComponent<AudioSettingsApplier>();
            SetReference(sound, "_mixer", AudioMixerBuilder.Ensure());
            SetReference(sound, "_settingsChannel", channel);
            return applier;
        }

        private static void CreateIfMissing<T>(string path) where T : ScriptableObject
        {
            if (AssetDatabase.LoadAssetAtPath<T>(path) != null)
            {
                return;
            }
            AssetDatabase.CreateAsset(ScriptableObject.CreateInstance<T>(), path);
            UnityEngine.Debug.Log($"[Greenkeeper] {typeof(T).Name} created at {path}");
        }

        /// <summary>
        /// M.5b economy data. Create-if-missing seeds (after creation the
        /// assets are the authority): channels, the Mower Pro visual (recoloured
        /// albedo, material, prefab variant), the three Pro tool definitions
        /// (copies of the base assets with upgraded stats), the Tier 2
        /// contract, the shop catalog. The existing Tier 1 contract only gets
        /// its empty promotion link filled.
        /// </summary>
        private static void EnsureEconomyAssets()
        {
            CreateIfMissing<EconomyEventChannelSO>(EconomyChannelPath);
            CreateIfMissing<IntEventChannelSO>(PurchaseRequestedChannelPath);
            CreateIfMissing<ToolUpgradeEventChannelSO>(ToolUpgradedChannelPath);

            EnsureMowerProVisual();

            if (AssetDatabase.LoadAssetAtPath<ToolDefinitionSO>(MowerProDefinitionPath) == null)
            {
                var pro = Object.Instantiate(LoadRequired<ToolDefinitionSO>(MowerDefinitionPath));
                pro.toolName = "Push Mower Pro";
                pro.mowWidthM = MowerProCutWidthM;
                pro.basketCapacityL = 80f;
                pro.moveSpeedMultiplier = 1.9f; // M.8.5: base 1.5 → Pro 1.9 → Elite ~2.3
                pro.modelPrefab = LoadRequired<GameObject>(MowerProPrefabPath);
                pro.unlockTier = 1;
                pro.price = 2500f;
                AssetDatabase.CreateAsset(pro, MowerProDefinitionPath);
                UnityEngine.Debug.Log("[Greenkeeper] Mower Pro definition created at " + MowerProDefinitionPath);
            }
            if (AssetDatabase.LoadAssetAtPath<LinerToolDefinitionSO>(LinerProDefinitionPath) == null)
            {
                var pro = Object.Instantiate(LoadRequired<LinerToolDefinitionSO>(LinerDefinitionPath));
                pro.toolName = "Push Liner Pro";
                pro.moveSpeedMultiplier = 1.3f;
                pro.paintFadeMultiplier = 0.5f;
                pro.modelPrefab = null; // keep the base liner's model (ToolVisualResolver)
                pro.unlockTier = 1;
                pro.price = 1500f;
                AssetDatabase.CreateAsset(pro, LinerProDefinitionPath);
                UnityEngine.Debug.Log("[Greenkeeper] Liner Pro definition created at " + LinerProDefinitionPath);
            }
            if (AssetDatabase.LoadAssetAtPath<HoseToolDefinitionSO>(HoseProDefinitionPath) == null)
            {
                var pro = Object.Instantiate(LoadRequired<HoseToolDefinitionSO>(HoseDefinitionPath));
                pro.toolName = "Hand Hose Pro";
                pro.pressureStepsLPerSec = new[] { 3f, 7f, 12f };
                pro.maxRangeM = 10f;
                pro.modelPrefab = null; // keep the base hose's model (ToolVisualResolver)
                pro.unlockTier = 1;
                pro.price = 1000f;
                AssetDatabase.CreateAsset(pro, HoseProDefinitionPath);
                UnityEngine.Debug.Log("[Greenkeeper] Hose Pro definition created at " + HoseProDefinitionPath);
            }

            if (AssetDatabase.LoadAssetAtPath<ContractSO>(ContractTier2Path) == null)
            {
                var tier2 = ScriptableObject.CreateInstance<ContractSO>();
                tier2.clubName = "Kuzeyliman Belediyespor";
                tier2.league = LoadRequired<LeagueStandardSO>(LeagueTier2Path);
                tier2.calendar = LoadRequired<SeasonCalendarSO>(SeasonCalendarPath);
                tier2.baseMatchFee = 2500;
                tier2.nextContract = null; // top of the MVP career
                tier2.seasonEndMatches = 3; // M.8.5b: the first season ends on its 3rd match
                AssetDatabase.CreateAsset(tier2, ContractTier2Path);
                UnityEngine.Debug.Log("[Greenkeeper] Contract created at " + ContractTier2Path);
            }
            var tier1 = LoadRequired<ContractSO>(ContractTier1Path);
            if (tier1.nextContract == null)
            {
                tier1.nextContract = LoadRequired<ContractSO>(ContractTier2Path);
            }
            // Persist the M.5b fields (field defaults) on the M.5a asset.
            EditorUtility.SetDirty(tier1);

            if (AssetDatabase.LoadAssetAtPath<ShopCatalogSO>(ShopCatalogPath) == null)
            {
                var catalog = ScriptableObject.CreateInstance<ShopCatalogSO>();
                catalog.offers = new[]
                {
                    new ShopCatalogSO.Offer
                    {
                        displayName = "Biçme Makinesi Pro",
                        description = "Kesim 0,50 → 0,65 m · sepet 50 → 80 L · %25 daha rahat itilir. Kırmızı gövde.",
                        upgrade = LoadRequired<ToolDefinitionSO>(MowerProDefinitionPath)
                    },
                    new ShopCatalogSO.Offer
                    {
                        displayName = "Çizgi Arabası Pro",
                        description = "%30 daha hızlı · boya iki kat dayanıklı (gece solması yarıya iner).",
                        upgrade = LoadRequired<LinerToolDefinitionSO>(LinerProDefinitionPath)
                    },
                    new ShopCatalogSO.Offer
                    {
                        displayName = "Yüksek Basınçlı Hortum",
                        description = "Basınç 2/5/9 → 3/7/12 L/s · menzil 8 → 10 m.",
                        upgrade = LoadRequired<HoseToolDefinitionSO>(HoseProDefinitionPath)
                    }
                };
                AssetDatabase.CreateAsset(catalog, ShopCatalogPath);
                UnityEngine.Debug.Log("[Greenkeeper] Shop catalog created at " + ShopCatalogPath);
            }
            AssetDatabase.SaveAssets();
        }

        /// <summary>
        /// Mower Pro visual (M.5b): same mesh, red body. URP _BaseColor
        /// multiplies the albedo, so a red tint over the dark-green body only
        /// darkens it — instead the albedo's green, saturated pixels are
        /// rotated to red (orange accents, grey metal, charcoal rubber kept).
        /// 📌 ART_DIRECTION §3 body colour exception, approved by Poyraz.
        /// The prefab is a variant of PF_PushMower: Pro material on the body
        /// slot and the Model child widened ×1.2 to match the 0.65 m cut.
        /// </summary>
        private static void EnsureMowerProVisual()
        {
            if (AssetDatabase.LoadAssetAtPath<Texture2D>(MowerProAlbedoPath) == null)
            {
                string source = System.IO.Path.GetFullPath(MowerAlbedoPath);
                var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                if (!texture.LoadImage(System.IO.File.ReadAllBytes(source)))
                {
                    throw new System.InvalidOperationException("Could not read " + MowerAlbedoPath);
                }
                Color32[] pixels = texture.GetPixels32();
                for (int i = 0; i < pixels.Length; i++)
                {
                    pixels[i] = MowerProRecolor.GreenToRed(pixels[i]);
                }
                texture.SetPixels32(pixels);
                System.IO.File.WriteAllBytes(System.IO.Path.GetFullPath(MowerProAlbedoPath), texture.EncodeToPNG());
                Object.DestroyImmediate(texture);
                AssetDatabase.ImportAsset(MowerProAlbedoPath);
                UnityEngine.Debug.Log("[Greenkeeper] Mower Pro albedo generated at " + MowerProAlbedoPath);
            }

            if (AssetDatabase.LoadAssetAtPath<Material>(MowerProMaterialPath) == null)
            {
                if (!AssetDatabase.CopyAsset(MowerMaterialPath, MowerProMaterialPath))
                {
                    throw new System.InvalidOperationException("Could not copy " + MowerMaterialPath);
                }
                var material = LoadRequired<Material>(MowerProMaterialPath);
                var albedo = LoadRequired<Texture2D>(MowerProAlbedoPath);
                material.SetTexture("_BaseMap", albedo);
                material.SetTexture("_MainTex", albedo);
                EditorUtility.SetDirty(material);
                UnityEngine.Debug.Log("[Greenkeeper] Mower Pro material created at " + MowerProMaterialPath);
            }

            if (AssetDatabase.LoadAssetAtPath<GameObject>(MowerProPrefabPath) == null)
            {
                var basePrefab = LoadRequired<GameObject>(MowerPrefabPath);
                var baseMaterial = LoadRequired<Material>(MowerMaterialPath);
                var proMaterial = LoadRequired<Material>(MowerProMaterialPath);
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(basePrefab);
                try
                {
                    Transform model = instance.transform.Find("Model");
                    if (model == null)
                    {
                        throw new System.InvalidOperationException("PF_PushMower has no 'Model' child.");
                    }
                    Vector3 scale = model.localScale;
                    model.localScale = new Vector3(scale.x * MowerProModelScaleX, scale.y, scale.z);

                    int swapped = 0;
                    foreach (Renderer renderer in instance.GetComponentsInChildren<Renderer>(true))
                    {
                        Material[] materials = renderer.sharedMaterials;
                        for (int i = 0; i < materials.Length; i++)
                        {
                            if (materials[i] == baseMaterial)
                            {
                                materials[i] = proMaterial;
                                swapped++;
                            }
                        }
                        renderer.sharedMaterials = materials;
                    }
                    if (swapped == 0)
                    {
                        throw new System.InvalidOperationException("PF_PushMower uses no M_PushMower slot to swap.");
                    }
                    PrefabUtility.SaveAsPrefabAsset(instance, MowerProPrefabPath);
                    UnityEngine.Debug.Log($"[Greenkeeper] Mower Pro prefab variant created at {MowerProPrefabPath} ({swapped} slot(s) swapped).");
                }
                finally
                {
                    Object.DestroyImmediate(instance);
                }
            }
        }

        private static T LoadRequired<T>(string path) where T : Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset == null)
            {
                throw new System.InvalidOperationException($"{typeof(T).Name} missing at {path}.");
            }
            return asset;
        }

        public static string InspectionItemPath(InspectionItemKind kind) =>
            InspectionItemPathPrefix + kind + ".asset";

        private static void EnsureInspectionItem(InspectionItemKind kind)
        {
            string path = InspectionItemPath(kind);
            if (AssetDatabase.LoadAssetAtPath<InspectionItemSO>(path) != null)
            {
                return;
            }
            var item = ScriptableObject.CreateInstance<InspectionItemSO>();
            ApplyCommentSeed(item, kind);
            AssetDatabase.CreateAsset(item, path);
            UnityEngine.Debug.Log("[Greenkeeper] Inspection item created at " + path);
        }

        /// <summary>
        /// Seed text of the report card comment pools (GDD §6.3 tone: serious
        /// but warm, light situational humour). Every line talks about ITS
        /// item's problem; the absent pool is for "not attempted at all"
        /// (lines only: zero coverage). Public so an existing asset can be
        /// re-seeded on request — the builder itself never overwrites one.
        /// </summary>
        public static void ApplyCommentSeed(InspectionItemSO item, InspectionItemKind kind)
        {
            item.kind = kind;
            switch (kind)
            {
                case InspectionItemKind.GrassHeight:
                    item.displayName = "Çim boyu";
                    item.goodLines = new[]
                    {
                        "Çim boyu standartta ve her yerde aynı; makineyi işini bilen biri sürmüş.",
                        "Boy eşit, cetveli çıkarmama bile gerek kalmadı."
                    };
                    item.okLines = new[]
                    {
                        "Çim boyu yer yer standardın dışında; birkaç geçiş daha lazım.",
                        "Boy dalgalı: kimi yer biçilmiş, kimi unutulmuş."
                    };
                    item.badLines = new[]
                    {
                        "Bu çimde top değil, kuzu otlatılır.",
                        "Çim boyu standardın çok dışında; makine bugün hiç çıkmamış gibi."
                    };
                    item.absentLines = new string[0];
                    break;
                case InspectionItemKind.Lines:
                    item.displayName = "Çizgiler";
                    item.goodLines = new[]
                    {
                        "Çizgiler net, düz ve eksiksiz; hakem memnun kalır.",
                        "Çizgiler cetvelle çekilmiş gibi."
                    };
                    item.okLines = new[]
                    {
                        "Çizgiler var ama yer yer titrek, eksik ya da soluk.",
                        "Çizgilerin bir kısmı yarım kalmış; tamamlanması lazım."
                    };
                    item.badLines = new[]
                    {
                        "Sanat eseri mi bu? Çizgiler ne düz ne tam.",
                        "Çizgiler zar zor seçiliyor; hakem ofsaytı neye göre verecek?"
                    };
                    item.absentLines = new[]
                    {
                        "Sahada tek bir çizgi yok; maçı neye göre oynatacağız?",
                        "Çizgi arabası bugün depodan hiç çıkmamış."
                    };
                    break;
                case InspectionItemKind.Moisture:
                    item.displayName = "Nem";
                    item.goodLines = new[]
                    {
                        "Zemin nemi tam kıvamında.",
                        "Su dengesi yerinde; top güzel yuvarlanır."
                    };
                    item.okLines = new[]
                    {
                        "Bazı bölgeler fazla kuru ya da fazla ıslak; hortumu biraz daha dengeli kullan.",
                        "Nem dengesi yer yer kaçmış."
                    };
                    item.badLines = new[]
                    {
                        "Saha ya çöl ya bataklık; oynanabilirlik risk altında.",
                        "Bu nemle top ya seker ya saplanır."
                    };
                    item.absentLines = new string[0];
                    break;
                default:
                    item.displayName = "Hasar";
                    item.goodLines = new[]
                    {
                        "Zeminde kayda değer hasar yok.",
                        "Zemin sağlam; krampon izi bile göremedim."
                    };
                    item.okLines = new[]
                    {
                        "Birkaç hasarlı bölge göze çarpıyor; onarılmalı.",
                        "Onarılmayı bekleyen yerler var."
                    };
                    item.badLines = new[]
                    {
                        "Saha savaş alanı gibi; hasar acilen onarılmalı.",
                        "Bu çukurlarda bilek burkulur."
                    };
                    item.absentLines = new string[0];
                    break;
            }
        }

        /// <summary>
        /// UI Toolkit panel settings (M.4). The theme file is authored in
        /// the repo (default runtime theme import) so the panel never warns
        /// about a missing theme. Create-if-missing.
        /// </summary>
        private static void EnsureUiAssets()
        {
            // M.9-UI: dynamic font assets the theme points at (built once).
            UiFontAssetBuilder.EnsureFontAssets();
            var existing = AssetDatabase.LoadAssetAtPath<PanelSettings>(PanelSettingsPath);
            if (existing != null)
            {
                if (existing.screenMatchMode != PanelScreenMatchMode.Expand)
                {
                    existing.screenMatchMode = PanelScreenMatchMode.Expand;
                    EditorUtility.SetDirty(existing);
                    AssetDatabase.SaveAssets();
                }
                return;
            }
            var theme = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(ThemePath);
            if (theme == null)
            {
                throw new System.InvalidOperationException($"UI theme not found at {ThemePath}.");
            }
            var panel = ScriptableObject.CreateInstance<PanelSettings>();
            panel.themeStyleSheet = theme;
            panel.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            panel.referenceResolution = new Vector2Int(1920, 1080);
            // M.10c: at least 1920 x 1080 units on every aspect; an ultra-wide
            // screen gains width instead of losing height.
            panel.screenMatchMode = PanelScreenMatchMode.Expand;
            AssetDatabase.CreateAsset(panel, PanelSettingsPath);
            AssetDatabase.SaveAssets();
            UnityEngine.Debug.Log("[Greenkeeper] Panel settings created at " + PanelSettingsPath);
        }

        /// <summary>M.10a: turf texture under short grass, wired into the grass settings.</summary>
        private static void EnsureGrassTexture()
        {
            var settings = LoadRequired<GrassRenderSettingsSO>(GrassSettingsPath);
            settings.groundDetailTexture = GrassTextureBuilder.Ensure();
            EditorUtility.SetDirty(settings);
        }

        /// <summary>M.10a: footprints from the models (geometry below 22 cm) plus a ~12 cm rim the driver can see.</summary>
        private static void EnsureToolContactShadows()
        {
            EnsureContactShadow(MowerPrefabPath, 0.54f, new Vector2(0.42f, 0.64f));
            EnsureContactShadow(MowerProPrefabPath, 0.54f, new Vector2(0.48f, 0.64f)); // variant: overrides the width
            EnsureContactShadow(StadiumPropBuilder.StadiumMowerPath, 0.54f, new Vector2(0.64f, 0.6f));
            EnsureContactShadow(PrefabsDir + "/PF_LineMarker.prefab", 0.21f, new Vector2(0.44f, 0.62f));
        }

        private static void EnsureContactShadow(string prefabPath, float forwardOffset, Vector2 halfSize)
        {
            GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
            try
            {
                if (!root.TryGetComponent(out ToolContactShadow contact))
                {
                    contact = root.AddComponent<ToolContactShadow>();
                }
                var serialized = new SerializedObject(contact);
                serialized.FindProperty("_forwardOffsetM").floatValue = forwardOffset;
                serialized.FindProperty("_halfSizeM").vector2Value = halfSize;
                if (serialized.ApplyModifiedPropertiesWithoutUndo() || PrefabUtility.IsAddedComponentOverride(contact)
                    || LoadRequired<GameObject>(prefabPath).GetComponent<ToolContactShadow>() == null)
                {
                    PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
                }
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        /// <summary>The renderer's SSAO feature, by type name: the class itself is internal to URP.</summary>
        private static ScriptableRendererFeature LoadAmbientOcclusionFeature()
        {
            foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath(MainRendererPath))
            {
                if (asset is ScriptableRendererFeature feature && feature.GetType().Name == "ScreenSpaceAmbientOcclusion")
                {
                    return feature;
                }
            }
            throw new System.InvalidOperationException("SSAO feature missing on PC_Renderer.");
        }

        /// <summary>
        /// M.10c: when every renderer of the pipeline asset has SSAO, the build
        /// drops the shader variants without it and the pitch turns black as
        /// soon as the player switches SSAO off. No camera uses this second
        /// renderer; listing it keeps those variants in the build.
        /// </summary>
        private static void EnsureRendererWithoutAmbientOcclusion()
        {
            if (AssetDatabase.LoadAssetAtPath<UniversalRendererData>(PlainRendererPath) == null)
            {
                if (!AssetDatabase.CopyAsset(MainRendererPath, PlainRendererPath))
                {
                    throw new System.InvalidOperationException($"Could not create {PlainRendererPath}.");
                }
                foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath(PlainRendererPath))
                {
                    if (asset is ScriptableRendererFeature)
                    {
                        Object.DestroyImmediate(asset, true);
                    }
                }
                var data = new SerializedObject(AssetDatabase.LoadAssetAtPath<UniversalRendererData>(PlainRendererPath));
                data.FindProperty("m_RendererFeatures").ClearArray();
                data.FindProperty("m_RendererFeatureMap").ClearArray();
                data.ApplyModifiedPropertiesWithoutUndo();
                AssetDatabase.SaveAssets();
            }

            var pipeline = new SerializedObject(AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(PipelineAssetPath));
            SerializedProperty renderers = pipeline.FindProperty("m_RendererDataList");
            renderers.arraySize = 2; // index 0 stays the default renderer
            renderers.GetArrayElementAtIndex(1).objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<UniversalRendererData>(PlainRendererPath);
            pipeline.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void EnsureCameraNoiseAsset()
        {
            // Built in code instead of loading a Cinemachine package preset:
            // package paths shift between versions, this stays deterministic.
            if (AssetDatabase.LoadAssetAtPath<NoiseSettings>(CameraNoisePath) != null)
            {
                return;
            }
            var noise = ScriptableObject.CreateInstance<NoiseSettings>();
            noise.PositionNoise = new NoiseSettings.TransformNoiseParams[0];
            noise.OrientationNoise = new[]
            {
                new NoiseSettings.TransformNoiseParams
                {
                    X = new NoiseSettings.NoiseParams { Amplitude = 0.8f, Frequency = 1.1f },
                    Y = new NoiseSettings.NoiseParams { Amplitude = 0.6f, Frequency = 0.9f },
                    Z = new NoiseSettings.NoiseParams { Amplitude = 0.25f, Frequency = 0.7f }
                }
            };
            AssetDatabase.CreateAsset(noise, CameraNoisePath);
            AssetDatabase.SaveAssets();
            UnityEngine.Debug.Log("[Greenkeeper] Camera noise profile created at " + CameraNoisePath);
        }

        private static Material CreateOrUpdateGroundMaterial()
        {
            // F0.4: the ground is the far-LOD half of the grass system — it
            // samples RT_GrassState via the PitchGround shader (TDD §3.3).
            Shader groundShader = AssetDatabase.LoadAssetAtPath<Shader>(GroundShaderPath);
            if (groundShader == null)
            {
                throw new System.InvalidOperationException(
                    $"Ground shader not found at {GroundShaderPath}.");
            }

            var material = AssetDatabase.LoadAssetAtPath<Material>(GroundMaterialPath);
            if (material == null)
            {
                material = new Material(groundShader);
                AssetDatabase.CreateAsset(material, GroundMaterialPath);
            }
            else if (material.shader != groundShader)
            {
                material.shader = groundShader;
            }
            EditorUtility.SetDirty(material);
            return material;
        }

        private static GameObject CreatePlayerPrefab()
        {
            var root = new GameObject("Player");
            try
            {
                CharacterController controller = root.AddComponent<CharacterController>();
                controller.height = 1.8f;
                controller.radius = 0.35f;
                controller.center = new Vector3(0f, 0.9f, 0f);

                PlayerInputProvider inputProvider = root.AddComponent<PlayerInputProvider>();
                var stadium = LoadRequired<StadiumDefinitionSO>(StadiumDefinitionPath);
                SetReference(root.AddComponent<FirstPersonController>(), "_stadium", stadium);
                // M.8.5a: fall below y −5 → spawn (spawn set on the instance); M.10b: also [R] held.
                SetReference(root.AddComponent<PlayerSafetyNet>(), "_holdChannel",
                    AssetDatabase.LoadAssetAtPath<FloatEventChannelSO>(RespawnHoldChannelPath));
                MouseLook mouseLook = root.AddComponent<MouseLook>();
                ToolController toolController = root.AddComponent<ToolController>();
                SetReference(toolController, "_stadium", stadium); // M.10c goal clearance

                // Asset reference lives in the prefab; scene references
                // (_pitch/_bridge) are wired on the scene instance.
                var mowerDefinition = AssetDatabase.LoadAssetAtPath<ToolDefinitionSO>(MowerDefinitionPath);
                SetReference(toolController, "_mowerDefinition", mowerDefinition);
                var linerDefinition = AssetDatabase.LoadAssetAtPath<LinerToolDefinitionSO>(LinerDefinitionPath);
                SetReference(toolController, "_linerDefinition", linerDefinition);
                var hoseDefinition = AssetDatabase.LoadAssetAtPath<HoseToolDefinitionSO>(HoseDefinitionPath);
                SetReference(toolController, "_hoseDefinition", hoseDefinition);
                SetReference(toolController, "_repairDefinition",
                    AssetDatabase.LoadAssetAtPath<RepairToolDefinitionSO>(RepairDefinitionPath));
                // Line guidance channel (M.3.5): an asset, so it lives in the prefab.
                var lineGuidanceChannel =
                    AssetDatabase.LoadAssetAtPath<FloatEventChannelSO>(LineGuidanceChannelPath);
                SetReference(toolController, "_lineGuidanceChannel", lineGuidanceChannel);
                // Shop upgrades (M.5b): an asset channel, so it lives in the prefab.
                SetReference(toolController, "_toolUpgradedChannel",
                    AssetDatabase.LoadAssetAtPath<ToolUpgradeEventChannelSO>(ToolUpgradedChannelPath));
                // Fuel and weather (M.10d): assets too; the fuel point is a scene object.
                SetReference(toolController, "_fuelTanks", LoadRequired<FuelTanksSO>(ProgressionAssetsBuilder.FuelPath));
                SetReference(toolController, "_dayConditionsChannel",
                    LoadRequired<DayConditionsEventChannelSO>(DayConditionsChannelPath));
                SetReference(toolController, "_lineLayout", LoadRequired<LineLayoutSO>(LineLayoutPath)); // laser liner
                // Cut line (M.8.5a): an asset channel, so it lives in the prefab.
                SetReference(toolController, "_mowerCutChannel",
                    AssetDatabase.LoadAssetAtPath<MowerCutEventChannelSO>(MowerCutChannelPath));

                // Feel layer (F0.7). CameraFeel._noise is a scene object,
                // wired on the instance.
                var workFxSettings = LoadRequired<WorkFxSettingsSO>(WorkFxSettingsPath);
                MowerAudio mowerAudio = root.AddComponent<MowerAudio>();
                SetReference(mowerAudio, "_workFx", workFxSettings);
                SetReference(mowerAudio, "_output", AudioMixerBuilder.Group(AudioMixerBuilder.EffectsGroup));
                WorkFx workFx = root.AddComponent<WorkFx>(); // M.10b; _bridge is wired on the instance
                SetReference(workFx, "_settings", workFxSettings);
                SetReference(workFx, "_clippingMaterial", LoadRequired<Material>(RepairBurstMaterialPath));
                SetReference(workFx, "_waterMaterial", LoadRequired<Material>(WaterFxMaterialPath));
                WireSoundSlot(root.AddComponent<RefuelAudio>(), "_clip", RefuelSfxName, AudioMixerBuilder.EffectsGroup);
                RepairAudio repairAudio = root.AddComponent<RepairAudio>(); // M.6 divot fork pokes
                SetReference(repairAudio, "_output", AudioMixerBuilder.Group(AudioMixerBuilder.EffectsGroup));
                SetReference(repairAudio, "_progressChannel",
                    AssetDatabase.LoadAssetAtPath<RepairProgressEventChannelSO>(RepairProgressChannelPath));
                RepairBurstFx repairBurst = root.AddComponent<RepairBurstFx>(); // M.6 polish
                SetReference(repairBurst, "_particleMaterial",
                    AssetDatabase.LoadAssetAtPath<Material>(RepairBurstMaterialPath));
                root.AddComponent<CameraFeel>();

                var cameraTarget = new GameObject("CameraTarget").transform;
                cameraTarget.SetParent(root.transform, false);
                cameraTarget.localPosition = new Vector3(0f, 1.65f, 0f);

                var actionsAsset = AssetDatabase.LoadAssetAtPath<InputActionAsset>(InputActionsPath);
                if (actionsAsset == null)
                {
                    throw new System.InvalidOperationException(
                        $"Input actions asset not found at {InputActionsPath}.");
                }

                var serializedInput = new SerializedObject(inputProvider);
                serializedInput.FindProperty("_actionsAsset").objectReferenceValue = actionsAsset;
                serializedInput.ApplyModifiedPropertiesWithoutUndo();
                // Modal UI channel (M.4): suspends player input under the report card.
                SetReference(inputProvider, "_uiModalChannel",
                    AssetDatabase.LoadAssetAtPath<BoolEventChannelSO>(UiModalChannelPath));

                var serialized = new SerializedObject(mouseLook);
                serialized.FindProperty("_pitchTarget").objectReferenceValue = cameraTarget;
                serialized.ApplyModifiedPropertiesWithoutUndo();

                return PrefabUtility.SaveAsPrefabAsset(root, PlayerPrefabPath);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        private static void CreateBootScene()
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var loader = new GameObject("BootLoader");
            loader.AddComponent<BootLoader>();
            EditorSceneManager.SaveScene(scene, ScenesDir + "/Boot.unity");
        }

        private static void CreateStadiumScene(Material groundMaterial, GameObject playerPrefab)
        {
            // DefaultGameObjects keeps the default skybox/ambient lighting setup.
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

            GameObject sun = GameObject.Find("Directional Light");
            sun.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
            Light light = sun.GetComponent<Light>();
            light.intensity = 1.2f;
            light.shadows = LightShadows.Soft;

            // 105x68 m pitch placeholder (built-in plane is 10x10 m at scale 1).
            GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground";
            ground.transform.localScale = new Vector3(10.5f, 1f, 6.8f);
            ground.GetComponent<MeshRenderer>().sharedMaterial = groundMaterial;
            ground.isStatic = true;

            var player = (GameObject)PrefabUtility.InstantiatePrefab(playerPrefab, scene);
            player.transform.position = PlayerSpawnPosition;
            // M.8.5a safety net / player key [R]: the spawn point is this placement.
            var safetyNet = new SerializedObject(player.GetComponent<PlayerSafetyNet>());
            safetyNet.FindProperty("_spawnPosition").vector3Value = PlayerSpawnPosition;
            safetyNet.FindProperty("_spawnYawDeg").floatValue = 0f;
            safetyNet.ApplyModifiedPropertiesWithoutUndo();
            Transform cameraTarget = player.transform.Find("CameraTarget");

            GameObject mainCamera = GameObject.Find("Main Camera");
            mainCamera.AddComponent<CinemachineBrain>();
            mainCamera.AddComponent<UniversalAdditionalCameraData>().renderPostProcessing = true; // M.10a

            var fpCamera = new GameObject("CM_FirstPerson");
            var cinemachineCamera = fpCamera.AddComponent<CinemachineCamera>();
            fpCamera.AddComponent<CinemachineHardLockToTarget>();
            fpCamera.AddComponent<CinemachineRotateWithFollowTarget>();
            cinemachineCamera.Follow = cameraTarget;
            ApplyFirstPersonLens(cinemachineCamera);

            // Camera feel noise (F0.7): amplitude is driven by CameraFeel.
            var cameraNoise = fpCamera.AddComponent<CinemachineBasicMultiChannelPerlin>();
            cameraNoise.NoiseProfile = AssetDatabase.LoadAssetAtPath<NoiseSettings>(CameraNoisePath);
            cameraNoise.AmplitudeGain = 0f;

            // Pitch grid host (F0.2). The stadium asset is loaded here, AFTER
            // NewScene: single-mode scene creation unloads unused assets, so a
            // reference held from before that call goes fake-null.
            var stadiumDefinition = AssetDatabase.LoadAssetAtPath<StadiumDefinitionSO>(StadiumDefinitionPath);

            // Time service (M.1)
            TimeSystem timeSystem = new GameObject("TimeSystem").AddComponent<TimeSystem>();

            var pitchGo = new GameObject("Pitch");
            PitchController pitchController = pitchGo.AddComponent<PitchController>();
            SetReference(pitchController, "_stadium", stadiumDefinition);
            SetReference(pitchController, "_timeSystem", timeSystem);

            // GPU render bridge (F0.3)
            var brushShader = AssetDatabase.LoadAssetAtPath<Shader>(BrushShaderPath);
            PitchRenderBridge renderBridge = pitchGo.AddComponent<PitchRenderBridge>();
            SetReference(renderBridge, "_stadium", stadiumDefinition);
            SetReference(renderBridge, "_brushShader", brushShader);
            SetReference(renderBridge, "_pitchController", pitchController);

            // Instanced grass renderer (F0.4)
            var grassSettings = AssetDatabase.LoadAssetAtPath<GrassRenderSettingsSO>(GrassSettingsPath);
            var grassShader = AssetDatabase.LoadAssetAtPath<Shader>(GrassShaderPath);
            GrassRenderer grassRenderer = pitchGo.AddComponent<GrassRenderer>();
            SetReference(grassRenderer, "_bridge", renderBridge);
            SetReference(grassRenderer, "_settings", grassSettings);
            SetReference(grassRenderer, "_grassShader", grassShader);

            PerfHud perfHud = new GameObject("Debug_PerfHud").AddComponent<PerfHud>();
            SetReference(perfHud, "_pitch", pitchController);
            SetReference(perfHud, "_renderBridge", renderBridge);
            SetReference(perfHud, "_grass", grassRenderer);

            // Invisible play-area boundary (M.8.5a): walls at the pitch lines +
            // StadiumDefinitionSO.boundaryMarginM, floor under the margin.
            PitchBoundary boundary = new GameObject("PitchBoundary").AddComponent<PitchBoundary>();
            SetReference(boundary, "_stadium", stadiumDefinition);
            // Solid goals (M.10c): posts, nets and the strip behind them.
            SetReference(new GameObject("GoalColliders").AddComponent<GoalColliders>(), "_stadium", stadiumDefinition);

            LookController lookController = CreateEnvironmentAndLook(stadiumDefinition, light, grassRenderer);

            PitchGridOverlay overlay = new GameObject("Debug_PitchOverlay").AddComponent<PitchGridOverlay>();
            SetReference(overlay, "_pitch", pitchController);

            // Ghost line guide (M.3.5): bakes the ideal lines into a static
            // mask; strength arrives over the guidance channel.
            var lineLayout = AssetDatabase.LoadAssetAtPath<LineLayoutSO>(LineLayoutPath);
            var lineGuidanceChannel =
                AssetDatabase.LoadAssetAtPath<FloatEventChannelSO>(LineGuidanceChannelPath);
            PitchLineGuide lineGuide = pitchGo.AddComponent<PitchLineGuide>();
            SetReference(lineGuide, "_lineLayout", lineLayout);
            SetReference(lineGuide, "_bridge", renderBridge);
            SetReference(lineGuide, "_guidanceChannel", lineGuidanceChannel);

            RtDebugViewer rtViewer = new GameObject("Debug_RtViewer").AddComponent<RtDebugViewer>();
            SetReference(rtViewer, "_bridge", renderBridge);
            SetReference(rtViewer, "_lineGuide", lineGuide);

            GrassDebugControls grassControls =
                new GameObject("Debug_GrassControls").AddComponent<GrassDebugControls>();
            SetReference(grassControls, "_grass", grassRenderer);

            // Tool wiring (F0.5): scene refs go on the prefab INSTANCE.
            var progressChannel = AssetDatabase.LoadAssetAtPath<FloatEventChannelSO>(MowProgressChannelPath);
            ToolController toolController = player.GetComponent<ToolController>();
            SetReference(toolController, "_pitch", pitchController);
            SetReference(toolController, "_bridge", renderBridge);
            // Fuel point in front of the shed (M.10d).
            var fuelStadium = LoadRequired<StadiumDefinitionSO>(StadiumDefinitionPath);
            var fuelPoint = (GameObject)PrefabUtility.InstantiatePrefab(LoadRequired<GameObject>(StadiumPropBuilder.FuelPointPath));
            fuelPoint.name = "FuelPoint";
            fuelPoint.transform.position = StadiumLayout.FuelPoint(
                new Vector2(fuelStadium.pitchLengthM, fuelStadium.pitchWidthM) * 0.5f, fuelStadium.boundaryMarginM);
            SetReference(toolController, "_fuelPoint", fuelPoint.transform);
            SprinklerField sprinklers = new GameObject("SprinklerField").AddComponent<SprinklerField>();
            SetReference(sprinklers, "_tools", toolController);
            SetReference(sprinklers, "_pitch", pitchController);
            SetReference(sprinklers, "_timeSystem", timeSystem);
            SetReference(sprinklers, "_workFx", player.GetComponent<WorkFx>());
            SetReference(sprinklers, "_waterMaterial", LoadRequired<Material>(WaterFxMaterialPath));
            WireSoundSlot(sprinklers, "_loopClip", SprinklerSfxName, AudioMixerBuilder.EffectsGroup);
            SetReference(player.GetComponent<WorkFx>(), "_bridge", renderBridge); // wet paint (M.10b)
            SetReference(lookController, "_workFx", player.GetComponent<WorkFx>());

            MowProgressTracker progressTracker =
                new GameObject("MowProgressTracker").AddComponent<MowProgressTracker>();
            SetReference(progressTracker, "_pitch", pitchController);
            SetReference(progressTracker, "_toolController", toolController);
            SetReference(progressTracker, "_progressChannel", progressChannel);

            MowHud mowHud = new GameObject("Debug_MowHud").AddComponent<MowHud>();
            SetReference(mowHud, "_toolController", toolController);
            SetReference(mowHud, "_progressChannel", progressChannel);

            // Line score debug view (M.2) + guide override readout (M.3.5)
            LineScoreHud lineScoreHud = new GameObject("Debug_LineScoreHud").AddComponent<LineScoreHud>();
            SetReference(lineScoreHud, "_toolController", toolController);
            SetReference(lineScoreHud, "_lineLayout", lineLayout);
            SetReference(lineScoreHud, "_lineGuide", lineGuide);

            // Hose / moisture dose debug view (M.3)
            HoseHud hoseHud = new GameObject("Debug_HoseHud").AddComponent<HoseHud>();
            SetReference(hoseHud, "_toolController", toolController);
            SetReference(hoseHud, "_pitch", pitchController);
            SetReference(hoseHud, "_grassSettings", grassSettings);

            // Divot fork debug view (M.6)
            RepairHud repairHud = new GameObject("Debug_RepairHud").AddComponent<RepairHud>();
            SetReference(repairHud, "_toolController", toolController);
            SetReference(repairHud, "_bridge", renderBridge);

            // Feel wiring (F0.7).
            CameraFeel cameraFeel = player.GetComponent<CameraFeel>();
            SetReference(cameraFeel, "_noise", cameraNoise);

            // Day-end pipeline (M.1)
            var dayEndedChannel = AssetDatabase.LoadAssetAtPath<DayEndedEventChannelSO>(DayEndedChannelPath);
            var growthProfile = AssetDatabase.LoadAssetAtPath<GrassGrowthProfileSO>(GrowthProfilePath);

            MowCompletionCelebration celebration =
                new GameObject("MowCompletion").AddComponent<MowCompletionCelebration>();
            SetReference(celebration, "_progressChannel", progressChannel);
            SetReference(celebration, "_dayEndedChannel", dayEndedChannel);
            SetReference(celebration, "_cameraFeel", cameraFeel);
            SetReference(celebration, "_output", AudioMixerBuilder.Group(AudioMixerBuilder.EffectsGroup));

            DayEndController dayEndController =
                new GameObject("DayEndController").AddComponent<DayEndController>();
            SetReference(dayEndController, "_timeSystem", timeSystem);
            SetReference(dayEndController, "_endDayHoldChannel",
                AssetDatabase.LoadAssetAtPath<FloatEventChannelSO>(EndDayHoldChannelPath));
            SetReference(dayEndController, "_pitch", pitchController);
            SetReference(dayEndController, "_bridge", renderBridge);
            SetReference(dayEndController, "_growthProfile", growthProfile);
            SetReference(dayEndController, "_dayEndedChannel", dayEndedChannel);
            SetReference(dayEndController, "_input", player.GetComponent<PlayerInputProvider>());

            // Inspection + report card (M.4): pipeline step 0, before the night.
            var inspectionChannel = AssetDatabase.LoadAssetAtPath<GradeEventChannelSO>(InspectionChannelPath);
            var uiModalChannel = AssetDatabase.LoadAssetAtPath<BoolEventChannelSO>(UiModalChannelPath);
            InspectionController inspection =
                new GameObject("InspectionController").AddComponent<InspectionController>();
            SetReference(inspection, "_pitch", pitchController);
            SetReference(inspection, "_lineLayout", lineLayout);
            SetReference(inspection, "_reportChannel", inspectionChannel);
            SetReferenceArray(inspection, "_leagues", new Object[]
            {
                AssetDatabase.LoadAssetAtPath<LeagueStandardSO>(LeagueTier1Path),
                AssetDatabase.LoadAssetAtPath<LeagueStandardSO>(LeagueTier2Path)
            });
            var itemAssets = new Object[PitchInspection.ItemCount];
            for (int k = 0; k < itemAssets.Length; k++)
            {
                itemAssets[k] = AssetDatabase.LoadAssetAtPath<InspectionItemSO>(
                    InspectionItemPath((InspectionItemKind)k));
            }
            SetReferenceArray(inspection, "_items", itemAssets);
            SetReference(dayEndController, "_inspection", inspection);
            SetReference(dayEndController, "_tools", toolController);

            var reportCardGo = new GameObject("UI_ReportCard");
            UIDocument reportDocument = reportCardGo.AddComponent<UIDocument>();
            reportDocument.panelSettings = AssetDatabase.LoadAssetAtPath<PanelSettings>(PanelSettingsPath);
            reportDocument.visualTreeAsset = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(ReportCardUxmlPath);
            if (reportDocument.panelSettings == null || reportDocument.visualTreeAsset == null)
            {
                throw new System.InvalidOperationException("Report card panel settings or UXML missing.");
            }
            ReportCardScreen reportCard = reportCardGo.AddComponent<ReportCardScreen>();
            SetReference(reportCard, "_document", reportDocument);
            SetReference(reportCard, "_reportChannel", inspectionChannel);
            SetReference(reportCard, "_uiModalChannel", uiModalChannel);
            WireStampSound(reportCard);

            InspectionHud inspectionHud = new GameObject("Debug_InspectionHud").AddComponent<InspectionHud>();
            SetReference(inspectionHud, "_inspection", inspection);
            SetReference(inspectionHud, "_toolController", toolController);
            SetReference(inspectionHud, "_pitch", pitchController);

            MorningSummaryPanel summaryPanel =
                new GameObject("UI_MorningSummary").AddComponent<MorningSummaryPanel>();
            SetReference(summaryPanel, "_dayEndedChannel", dayEndedChannel);
            SetReference(summaryPanel, "_timeSystem", timeSystem);
            SetReference(summaryPanel, "_uiModalChannel", uiModalChannel);
            // M.9-UI: the note sits under the report card / shop (modal screens).
            SetReference(summaryPanel, "_document", CreateDocument(summaryPanel.gameObject, MorningSummaryUxmlPath, 5));

            // Contract + match day (M.5a). Assets loaded after NewScene (see above).
            var contractOffered = AssetDatabase.LoadAssetAtPath<ContractEventChannelSO>(ContractOfferedChannelPath);
            var contractAccepted = AssetDatabase.LoadAssetAtPath<ContractEventChannelSO>(ContractAcceptedChannelPath);
            var matchFinished = AssetDatabase.LoadAssetAtPath<MatchFinishedEventChannelSO>(MatchFinishedChannelPath);

            MatchController match = new GameObject("MatchController").AddComponent<MatchController>();
            SetReference(match, "_pitch", pitchController);
            SetReference(match, "_profile", AssetDatabase.LoadAssetAtPath<MatchDamageProfileSO>(MatchDamageProfilePath));
            SetReference(match, "_contractAcceptedChannel", contractAccepted);
            SetReference(match, "_matchFinishedChannel", matchFinished);
            SetReference(dayEndController, "_match", match);
            SetReference(dayEndController, "_dayStatusChannel",
                AssetDatabase.LoadAssetAtPath<DayStatusEventChannelSO>(DayStatusChannelPath));
            SetReference(inspection, "_contractAcceptedChannel", contractAccepted);
            SetReference(summaryPanel, "_matchFinishedChannel", matchFinished);
            SetReference(summaryPanel, "_contractOfferedChannel", contractOffered);
            SetReference(summaryPanel, "_contractAcceptedChannel", contractAccepted);

            ContractController contract = new GameObject("ContractController").AddComponent<ContractController>();
            SetReference(contract, "_timeSystem", timeSystem);
            SetReference(contract, "_initialContract", AssetDatabase.LoadAssetAtPath<ContractSO>(ContractTier1Path));
            SetReference(contract, "_offeredChannel", contractOffered);
            SetReference(contract, "_acceptedChannel", contractAccepted);

            var contractPanelGo = new GameObject("UI_ContractPanel");
            UIDocument contractDocument = contractPanelGo.AddComponent<UIDocument>();
            contractDocument.panelSettings = AssetDatabase.LoadAssetAtPath<PanelSettings>(PanelSettingsPath);
            contractDocument.visualTreeAsset = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(ContractPanelUxmlPath);
            if (contractDocument.panelSettings == null || contractDocument.visualTreeAsset == null)
            {
                throw new System.InvalidOperationException("Contract panel settings or UXML missing.");
            }
            ContractPanelScreen contractPanel = contractPanelGo.AddComponent<ContractPanelScreen>();
            SetReference(contractPanel, "_document", contractDocument);
            SetReference(contractPanel, "_offeredChannel", contractOffered);
            SetReference(contractPanel, "_acceptedChannel", contractAccepted);
            SetReference(contractPanel, "_uiModalChannel", uiModalChannel);

            SetReference(inspectionHud, "_match", match);
            SetReference(inspectionHud, "_bridge", renderBridge);
            SetReference(inspectionHud, "_timeSystem", timeSystem);

            // Day plans (M.10d): weather and small events, announced on one channel.
            var dayConditions = LoadRequired<DayConditionsEventChannelSO>(DayConditionsChannelPath);
            var dayEvents = LoadRequired<DayEventProfileSO>(ProgressionAssetsBuilder.EventsPath);
            DayEventProps dayProps = new GameObject("DayEventProps").AddComponent<DayEventProps>();
            SetReference(dayProps, "_pitch", pitchController);
            SetReference(dayProps, "_events", dayEvents);
            SetReference(dayProps, "_conditionsChannel", dayConditions);
            SetReference(dayProps, "_heapPrefab", LoadRequired<GameObject>(StadiumPropBuilder.MoleHeapPath));
            SetReference(dayProps, "_conePrefab", LoadRequired<GameObject>(StadiumPropBuilder.ConePath));
            DayPlanController dayPlans = new GameObject("DayPlanController").AddComponent<DayPlanController>();
            SetReference(dayPlans, "_timeSystem", timeSystem);
            SetReference(dayPlans, "_pitch", pitchController);
            SetReference(dayPlans, "_weather", LoadRequired<WeatherProfileSO>(ProgressionAssetsBuilder.WeatherPath));
            SetReference(dayPlans, "_events", dayEvents);
            SetReference(dayPlans, "_matchDamage", LoadRequired<MatchDamageProfileSO>(MatchDamageProfilePath));
            SetReference(dayPlans, "_environment", LoadRequired<StadiumEnvironmentSO>(StadiumPropBuilder.EnvironmentPath));
            SetReference(dayPlans, "_look", LoadRequired<LookProfileSO>(LookAssetBuilder.ProfilePath));
            SetReference(dayPlans, "_props", dayProps);
            SetReference(dayPlans, "_contractAcceptedChannel", contractAccepted);
            SetReference(dayPlans, "_conditionsChannel", dayConditions);
            SetReference(dayEndController, "_dayPlans", dayPlans);
            SetReference(inspection, "_dayConditionsChannel", dayConditions);
            SetReference(summaryPanel, "_dayConditionsChannel", dayConditions);
            LookDebugPanel debugPanel = GameObject.Find("Debug_LookPanel").GetComponent<LookDebugPanel>();
            SetReference(debugPanel, "_dayPlans", dayPlans);
            SetReference(debugPanel, "_pitch", pitchController);

            TimeHud timeHud = new GameObject("Debug_TimeHud").AddComponent<TimeHud>();
            SetReference(timeHud, "_timeSystem", timeSystem);

            // Economy, promotion, shop (M.5b). Assets loaded after NewScene.
            var economyChannel = AssetDatabase.LoadAssetAtPath<EconomyEventChannelSO>(EconomyChannelPath);
            var purchaseRequested = AssetDatabase.LoadAssetAtPath<IntEventChannelSO>(PurchaseRequestedChannelPath);
            var toolUpgraded = AssetDatabase.LoadAssetAtPath<ToolUpgradeEventChannelSO>(ToolUpgradedChannelPath);
            var shopCatalog = AssetDatabase.LoadAssetAtPath<ShopCatalogSO>(ShopCatalogPath);

            EconomyController economy = new GameObject("EconomyController").AddComponent<EconomyController>();
            SetReference(economy, "_contracts", contract);
            SetReference(economy, "_catalog", shopCatalog);
            SetReference(economy, "_inspectionChannel", inspectionChannel);
            SetReference(economy, "_contractAcceptedChannel", contractAccepted);
            SetReference(economy, "_economyChannel", economyChannel);
            SetReference(economy, "_purchaseRequestedChannel", purchaseRequested);
            SetReference(economy, "_toolUpgradedChannel", toolUpgraded);
            SetReference(economy, "_dayConditionsChannel", dayConditions);
            SetReference(dayEndController, "_economy", economy);

            // Season end (M.8.5b): log + card announcement; the economy records matches.
            var seasonCompleted = AssetDatabase.LoadAssetAtPath<SeasonCompletedEventChannelSO>(SeasonCompletedChannelPath);
            var seasonClosed = AssetDatabase.LoadAssetAtPath<BoolEventChannelSO>(SeasonScreenClosedChannelPath);
            SeasonController season = new GameObject("SeasonController").AddComponent<SeasonController>();
            SetReference(season, "_timeSystem", timeSystem);
            SetReference(season, "_contracts", contract);
            SetReference(season, "_completedChannel", seasonCompleted);
            SetReference(season, "_screenClosedChannel", seasonClosed);
            SetReference(economy, "_season", season);
            PitchPhotographer photographer = season.gameObject.AddComponent<PitchPhotographer>();
            SetReference(photographer, "_stadium", LoadRequired<StadiumDefinitionSO>(StadiumDefinitionPath));
            SetReference(photographer, "_look", lookController);
            SetReference(season, "_photographer", photographer);
            SetReference(dayEndController, "_season", season);

            var shopGo = new GameObject("UI_Shop");
            UIDocument shopDocument = CreateDocument(shopGo, ShopUxmlPath, 10);
            ShopScreen shop = shopGo.AddComponent<ShopScreen>();
            SetReference(shop, "_document", shopDocument);
            SetReference(shop, "_catalog", shopCatalog);
            SetReference(shop, "_timeSystem", timeSystem);
            SetReference(shop, "_economyChannel", economyChannel);
            SetReference(shop, "_purchaseRequestedChannel", purchaseRequested);
            SetReference(shop, "_uiModalChannel", uiModalChannel);

            SetReference(reportCard, "_economyChannel", economyChannel);
            SetReference(reportCard, "_shop", shop);
            SetReference(summaryPanel, "_economyChannel", economyChannel);

            var hudGo = new GameObject("UI_Hud");
            UIDocument hudDocument = CreateDocument(hudGo, HudUxmlPath, -10);
            HudScreen hud = hudGo.AddComponent<HudScreen>();
            SetReference(hud, "_document", hudDocument);
            SetReference(hud, "_economyChannel", economyChannel);
            SetReference(hud, "_contractAcceptedChannel", contractAccepted);
            SetReference(hud, "_timeSystem", timeSystem);
            SetReference(hud, "_uiModalChannel", uiModalChannel);

            // Player-facing repair progress (M.6 polish).
            var repairProgressChannel =
                AssetDatabase.LoadAssetAtPath<RepairProgressEventChannelSO>(RepairProgressChannelPath);
            SetReference(hud, "_repairProgressChannel", repairProgressChannel);
            // Day indicator + cut line (M.8.5a).
            SetReference(hud, "_dayStatusChannel",
                AssetDatabase.LoadAssetAtPath<DayStatusEventChannelSO>(DayStatusChannelPath));
            SetReference(hud, "_dayConditionsChannel", dayConditions);
            SetReference(hud, "_mowerCutChannel",
                AssetDatabase.LoadAssetAtPath<MowerCutEventChannelSO>(MowerCutChannelPath));
            SetReference(hud, "_endDayHoldChannel",
                AssetDatabase.LoadAssetAtPath<FloatEventChannelSO>(EndDayHoldChannelPath));
            SetReference(hud, "_respawnHoldChannel",
                AssetDatabase.LoadAssetAtPath<FloatEventChannelSO>(RespawnHoldChannelPath));
            // Held-tool readout (M.10b): aimed spot + whole-pitch share.
            var readoutChannel = AssetDatabase.LoadAssetAtPath<ToolReadoutEventChannelSO>(ToolReadoutChannelPath);
            SetReference(hud, "_toolReadoutChannel", readoutChannel);
            ToolReadoutPublisher readoutPublisher =
                new GameObject("ToolReadoutPublisher").AddComponent<ToolReadoutPublisher>();
            SetReference(readoutPublisher, "_pitch", pitchController);
            SetReference(readoutPublisher, "_tools", toolController);
            SetReference(readoutPublisher, "_inspection", inspection);
            SetReference(readoutPublisher, "_timeSystem", timeSystem);
            SetReference(readoutPublisher, "_channel", readoutChannel);
            SetReference(inspectionHud, "_readout", readoutPublisher);
            // Pitch view (M.10b): Tab colours the field for the held tool.
            var pitchViewChannel = AssetDatabase.LoadAssetAtPath<BoolEventChannelSO>(PitchViewChannelPath);
            SetReference(hud, "_pitchViewChannel", pitchViewChannel);
            PitchViewController pitchView = new GameObject("PitchView").AddComponent<PitchViewController>();
            SetReference(pitchView, "_input", player.GetComponent<PlayerInputProvider>());
            SetReference(pitchView, "_tools", toolController);
            SetReference(pitchView, "_inspection", inspection);
            SetReference(pitchView, "_stadium", AssetDatabase.LoadAssetAtPath<StadiumDefinitionSO>(StadiumDefinitionPath));
            SetReference(pitchView, "_shownChannel", pitchViewChannel);
            RepairProgressTracker repairTracker =
                new GameObject("RepairProgressTracker").AddComponent<RepairProgressTracker>();
            SetReference(repairTracker, "_pitch", pitchController);
            SetReference(repairTracker, "_toolController", toolController);
            SetReference(repairTracker, "_progressChannel", repairProgressChannel);
            SetReference(repairTracker, "_dayEndedChannel", dayEndedChannel);
            SetReference(repairHud, "_tracker", repairTracker);

            EconomyHud economyHud = new GameObject("Debug_EconomyHud").AddComponent<EconomyHud>();
            SetReference(economyHud, "_economy", economy);
            SetReference(economyHud, "_contracts", contract);
            SetReference(economyHud, "_season", season);
            new GameObject("Debug_HudToggle").AddComponent<DebugHudToggle>();

            // Save/load (M.8a): orchestrator like the day-end pipeline (step 3
            // calls it directly); applies a Continue save before other Starts.
            SaveController save = new GameObject("SaveController").AddComponent<SaveController>();
            SetReference(save, "_registry", AssetDatabase.LoadAssetAtPath<SaveRegistrySO>(SaveRegistryPath));
            SetReference(save, "_timeSystem", timeSystem);
            SetReference(save, "_pitch", pitchController);
            SetReference(save, "_bridge", renderBridge);
            SetReference(save, "_tools", toolController);
            SetReference(save, "_economy", economy);
            SetReference(save, "_contracts", contract);
            SetReference(save, "_season", season);
            SetReference(save, "_match", match);
            SetReference(save, "_player", player.GetComponent<FirstPersonController>());
            SetReference(save, "_look", player.GetComponent<MouseLook>());
            SetReference(save, "_repairTracker", repairTracker);
            SetReference(save, "_celebration", celebration);
            SetReference(save, "_dayPlans", dayPlans);
            SetReference(save, "_saveRequestedChannel",
                AssetDatabase.LoadAssetAtPath<SaveRequestEventChannelSO>(SaveRequestedChannelPath));
            SetReference(save, "_saveCompletedChannel",
                AssetDatabase.LoadAssetAtPath<SaveCompletedEventChannelSO>(SaveCompletedChannelPath));
            SetReference(dayEndController, "_save", save);

            SaveHud saveHud = new GameObject("Debug_SaveHud").AddComponent<SaveHud>();
            SetReference(saveHud, "_save", save);
            SetReference(saveHud, "_bridge", renderBridge);

            // Settings + pause menu (M.8b). Assets loaded after NewScene.
            var settingsDefinition = AssetDatabase.LoadAssetAtPath<SettingsDefinitionSO>(SettingsDefinitionPath);
            var settingsChannel = AssetDatabase.LoadAssetAtPath<SettingsEventChannelSO>(SettingsChannelPath);
            SettingsApplier settingsApplier = CreateSettingsAppliers(settingsDefinition, settingsChannel);
            SetReference(settingsApplier, "_visuals", lookController);
            SetReference(settingsApplier, "_cameraFeel", cameraFeel);
            SetReference(settingsApplier, "_pitchView", pitchView);
            SetReference(hud, "_settingsChannel", settingsChannel);
            SetReference(hud, "_actions", LoadRequired<InputActionAsset>(InputActionsPath));
            SetReference(settingsApplier, "_camera", cinemachineCamera);
            SetReference(settingsApplier, "_look", player.GetComponent<MouseLook>());

            var pauseGo = new GameObject("UI_PauseMenu");
            UIDocument pauseDocument = CreateDocument(pauseGo, PauseMenuUxmlPath, 20);
            PauseMenuScreen pauseMenu = pauseGo.AddComponent<PauseMenuScreen>();
            SetReference(pauseMenu, "_document", pauseDocument);
            SetReference(pauseMenu, "_timeSystem", timeSystem);
            SetReference(pauseMenu, "_uiModalChannel", uiModalChannel);
            SetReference(pauseMenu, "_saveRequestedChannel",
                AssetDatabase.LoadAssetAtPath<SaveRequestEventChannelSO>(SaveRequestedChannelPath));
            SetReference(pauseMenu, "_saveCompletedChannel",
                AssetDatabase.LoadAssetAtPath<SaveCompletedEventChannelSO>(SaveCompletedChannelPath));
            SetReference(pauseMenu, "_settingsDefinition", settingsDefinition);
            SetReference(pauseMenu, "_settingsChannel", settingsChannel);
            SetReference(pauseMenu, "_actions", LoadRequired<InputActionAsset>(InputActionsPath));

            // Season report card (M.8.5b): above the shop, under the pause menu.
            var seasonGo = new GameObject("UI_SeasonComplete");
            UIDocument seasonDocument = CreateDocument(seasonGo, SeasonCompleteUxmlPath, 15);
            SeasonCompleteScreen seasonScreen = seasonGo.AddComponent<SeasonCompleteScreen>();
            SetReference(seasonScreen, "_document", seasonDocument);
            SetReference(seasonScreen, "_timeSystem", timeSystem);
            SetReference(seasonScreen, "_completedChannel", seasonCompleted);
            SetReference(seasonScreen, "_screenClosedChannel", seasonClosed);
            SetReference(seasonScreen, "_uiModalChannel", uiModalChannel);
            WireStampSound(seasonScreen);
            SetReference(seasonScreen, "_saveRequestedChannel",
                AssetDatabase.LoadAssetAtPath<SaveRequestEventChannelSO>(SaveRequestedChannelPath));
            SetReference(seasonScreen, "_saveCompletedChannel",
                AssetDatabase.LoadAssetAtPath<SaveCompletedEventChannelSO>(SaveCompletedChannelPath));

            // Menu keys (M.10b): one reader for every screen.
            PanelKeyRouter keys = new GameObject("UI_PanelKeys").AddComponent<PanelKeyRouter>();
            SetReference(keys, "_pauseMenu", pauseMenu);
            SetReference(keys, "_shop", shop);
            foreach (MonoBehaviour screen in new MonoBehaviour[]
                { reportCard, summaryPanel, contractPanel, shop, pauseMenu, seasonScreen })
            {
                SetReference(screen, "_keys", keys);
            }

            EditorSceneManager.SaveScene(scene, ScenesDir + "/Stadium.unity");
        }

        /// <summary>
        /// Surroundings, light, sky and post-processing (M.10a). Assets are
        /// loaded here, after NewScene. Nothing in it carries a collider.
        /// </summary>
        private static LookController CreateEnvironmentAndLook(StadiumDefinitionSO stadium, Light sun, GrassRenderer grass)
        {
            GameObject surroundings = GameObject.CreatePrimitive(PrimitiveType.Plane);
            surroundings.name = "Surroundings";
            Object.DestroyImmediate(surroundings.GetComponent<Collider>());
            surroundings.transform.localScale = new Vector3(120f, 1f, 120f); // to the horizon, fades into the fog
            var surroundingsRenderer = surroundings.GetComponent<MeshRenderer>();
            surroundingsRenderer.sharedMaterial = LoadRequired<Material>(LookAssetBuilder.GroundMaterialPath);
            surroundingsRenderer.shadowCastingMode = ShadowCastingMode.Off;

            StadiumEnvironment environment = new GameObject("StadiumEnvironment").AddComponent<StadiumEnvironment>();
            SetReference(environment, "_stadium", stadium);
            SetReference(environment, "_environment", LoadRequired<StadiumEnvironmentSO>(StadiumPropBuilder.EnvironmentPath));

            SetReference(environment, "_contractAcceptedChannel", LoadRequired<ContractEventChannelSO>(ContractAcceptedChannelPath));

            LookController look = new GameObject("Look").AddComponent<LookController>();
            Volume volume = look.gameObject.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = LoadRequired<VolumeProfile>(LookAssetBuilder.PostProfilePath);
            SetReference(look, "_sun", sun);
            SetReference(look, "_skyMaterial", LoadRequired<Material>(LookAssetBuilder.SkyMaterialPath));
            SetReference(look, "_volume", volume);
            SetReference(look, "_profile", LoadRequired<LookProfileSO>(LookAssetBuilder.ProfilePath));
            SetReference(look, "_dayStatusChannel", LoadRequired<DayStatusEventChannelSO>(DayStatusChannelPath));
            SetReference(look, "_environment", environment);
            SetReference(look, "_conditionsChannel", LoadRequired<DayConditionsEventChannelSO>(DayConditionsChannelPath));
            SetReference(look, "_weatherProfile", LoadRequired<WeatherProfileSO>(ProgressionAssetsBuilder.WeatherPath));
            RainFx rain = look.gameObject.AddComponent<RainFx>();
            SetReference(rain, "_material", LoadRequired<Material>(WaterFxMaterialPath));
            WireSoundSlot(rain, "_loopClip", RainSfxName, AudioMixerBuilder.AmbienceGroup);
            SetReference(look, "_rain", rain);
            SetReference(look, "_grass", grass);
            SetReference(look, "_ambientOcclusion", LoadAmbientOcclusionFeature());

            LookDebugPanel panel = new GameObject("Debug_LookPanel").AddComponent<LookDebugPanel>();
            SetReference(panel, "_look", look);
            SetReference(panel, "_environment", environment);
            return look;
        }

        /// <summary>
        /// M.9-UI stamp SFX slot: a 2D AudioSource on the screen; the clip is
        /// wired only if <see cref="StampSfxPath"/> exists, else the stamp lands silently.
        /// </summary>
        private static void WireStampSound(MonoBehaviour screen)
        {
            AudioSource source = screen.gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.outputAudioMixerGroup = AudioMixerBuilder.Group(AudioMixerBuilder.InterfaceGroup);
            SetReference(screen, "_sfx", source);
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(StampSfxPath);
            if (clip != null)
            {
                SetReference(screen, "_stampClip", clip);
            }
        }

        /// <summary>M.10d sound slot: mixer group always, the clip only if Audio/ has the file.</summary>
        private static void WireSoundSlot(MonoBehaviour target, string clipField, string clipName, string group)
        {
            SetReference(target, "_output", AudioMixerBuilder.Group(group));
            foreach (string extension in new[] { ".wav", ".ogg" })
            {
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/Audio/" + clipName + extension);
                if (clip != null)
                {
                    SetReference(target, clipField, clip);
                    return;
                }
            }
        }

        /// <summary>UIDocument on the shared panel settings; sortingOrder keeps the HUD under modal screens.</summary>
        private static UIDocument CreateDocument(GameObject go, string uxmlPath, float sortingOrder)
        {
            UIDocument document = go.AddComponent<UIDocument>();
            document.panelSettings = AssetDatabase.LoadAssetAtPath<PanelSettings>(PanelSettingsPath);
            document.visualTreeAsset = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(uxmlPath);
            document.sortingOrder = sortingOrder;
            if (document.panelSettings == null || document.visualTreeAsset == null)
            {
                throw new System.InvalidOperationException($"Panel settings or UXML missing ({uxmlPath}).");
            }
            return document;
        }

        /// <summary>Player placement in a new Stadium scene; also the safety-net spawn point (M.8.5a).</summary>
        public static readonly Vector3 PlayerSpawnPosition = new Vector3(0f, 0.05f, 0f);

        private static void SetReference(Object target, string fieldName, Object value)
        {
            if (value == null)
            {
                throw new System.InvalidOperationException(
                    $"Refusing to write a null reference into {target.GetType().Name}.{fieldName} — " +
                    "the source object is missing or was invalidated by a reimport.");
            }

            var serialized = new SerializedObject(target);
            SerializedProperty property = serialized.FindProperty(fieldName);
            if (property == null)
            {
                throw new System.InvalidOperationException(
                    $"Serialized field '{fieldName}' not found on {target.GetType().Name}.");
            }
            property.objectReferenceValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetReferenceArray(Object target, string fieldName, Object[] values)
        {
            var serialized = new SerializedObject(target);
            SerializedProperty property = serialized.FindProperty(fieldName);
            if (property == null || !property.isArray)
            {
                throw new System.InvalidOperationException(
                    $"Serialized array '{fieldName}' not found on {target.GetType().Name}.");
            }
            property.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++)
            {
                if (values[i] == null)
                {
                    throw new System.InvalidOperationException(
                        $"Refusing to write a null element into {target.GetType().Name}.{fieldName}[{i}].");
                }
                property.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
