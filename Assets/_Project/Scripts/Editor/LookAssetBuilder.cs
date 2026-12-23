using Greenkeeper.Gameplay;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Greenkeeper.EditorTools
{
    /// <summary>
    /// Creates the look assets (M.10a) if they are missing: look profiles, sky
    /// and surroundings materials, post-processing profile. Existing assets
    /// keep their tuned values.
    /// </summary>
    public static class LookAssetBuilder
    {
        public const string SkyMaterialPath = "Assets/_Project/Art/Materials/M_StadiumSky.mat";
        public const string GroundMaterialPath = "Assets/_Project/Art/Materials/M_StadiumGround.mat";
        public const string PostProfilePath = "Assets/_Project/Settings/Post_Stadium.asset";

        /// <summary>M.10a trials; index 0 is what the game shows.</summary>
        public static readonly string[] ProfilePaths =
        {
            "Assets/_Project/Data/Look_WarmMorning.asset",
            "Assets/_Project/Data/Look_Broadcast.asset",
            "Assets/_Project/Data/Look_Soft.asset",
        };

        public static void Ensure()
        {
            EnsureMaterial(SkyMaterialPath, "Greenkeeper/StadiumSky");
            EnsureMaterial(GroundMaterialPath, "Greenkeeper/StadiumGround");
            EnsurePostProfile();
            EnsureProfile(ProfilePaths[0], WarmMorning);
            EnsureProfile(ProfilePaths[1], Broadcast);
            EnsureProfile(ProfilePaths[2], Soft);
        }

        private static void EnsureMaterial(string path, string shaderName)
        {
            if (AssetDatabase.LoadAssetAtPath<Material>(path) != null)
            {
                return;
            }
            Shader shader = Shader.Find(shaderName);
            if (shader == null)
            {
                throw new System.InvalidOperationException($"Shader '{shaderName}' not found.");
            }
            AssetDatabase.CreateAsset(new Material(shader), path);
        }

        private static void EnsurePostProfile()
        {
            if (AssetDatabase.LoadAssetAtPath<VolumeProfile>(PostProfilePath) != null)
            {
                return;
            }
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, PostProfilePath);
            Add<Tonemapping>(profile);
            Add<ColorAdjustments>(profile);
            Add<WhiteBalance>(profile);
            Add<SplitToning>(profile);
            Add<Bloom>(profile);
            Add<Vignette>(profile).smoothness.Override(0.45f);
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
        }

        private static T Add<T>(VolumeProfile profile) where T : VolumeComponent
        {
            T component = profile.Add<T>();
            component.name = typeof(T).Name;
            AssetDatabase.AddObjectToAsset(component, profile);
            return component;
        }

        private static void EnsureProfile(string path, System.Action<LookProfileSO> fill)
        {
            if (AssetDatabase.LoadAssetAtPath<LookProfileSO>(path) != null)
            {
                return;
            }
            var profile = ScriptableObject.CreateInstance<LookProfileSO>();
            fill(profile);
            AssetDatabase.CreateAsset(profile, path);
        }

        private static Color C(string hex)
        {
            ColorUtility.TryParseHtmlString(hex, out Color color);
            return color;
        }

        private static void WarmMorning(LookProfileSO p)
        {
            p.displayName = "Sıcak sabah";
            p.keys = new[]
            {
                new LookKey
                {
                    sunElevationDeg = 21f, sunAzimuthDeg = 112f, sunColor = C("#FFD29C"), sunIntensity = 2.9f, shadowStrength = 0.9f,
                    ambientSky = C("#A9C0DA"), ambientEquator = C("#B8B4A4"), ambientGround = C("#66704C"),
                    skyBrightness = 1.45f, skyTop = C("#4C92D8"), skyHorizon = C("#FFE3B4"), sunGlow = C("#FFBE70"), cloudColor = C("#FFF6E8"), cloudCover = 0.42f,
                    hillColor = C("#7FA39A"), fogColor = C("#F8DDB2"), fogDensity = 0.004f
                }
            };
            p.tonemap = LookTonemap.Neutral;
            p.exposureEv = 0.1f; p.contrast = 14f; p.saturation = 8f; p.temperature = 9f;
            p.splitShadows = C("#74808C"); p.splitHighlights = C("#8C8070");
            p.bloomIntensity = 0.4f; p.bloomThreshold = 1.05f; p.bloomScatter = 0.65f; p.vignette = 0.2f;
        }

        private static void Broadcast(LookProfileSO p)
        {
            p.displayName = "Yayın";
            p.keys = new[]
            {
                new LookKey
                {
                    sunElevationDeg = 44f, sunAzimuthDeg = 150f, sunColor = C("#FFF2DC"), sunIntensity = 2.4f, shadowStrength = 1f,
                    ambientSky = C("#93B4DC"), ambientEquator = C("#A2AEAC"), ambientGround = C("#46573A"),
                    skyBrightness = 1.3f, skyTop = C("#2C74CC"), skyHorizon = C("#BFDCF0"), sunGlow = C("#FFF0D0"), cloudColor = C("#FFFFFF"), cloudCover = 0.34f,
                    hillColor = C("#4F7A72"), fogColor = C("#C2DAE8"), fogDensity = 0.0022f
                }
            };
            p.tonemap = LookTonemap.Aces;
            p.exposureEv = -0.15f; p.contrast = 6f; p.saturation = 12f; p.temperature = 0f;
            p.bloomIntensity = 0.2f; p.bloomThreshold = 1.15f; p.bloomScatter = 0.55f; p.vignette = 0.16f;
        }

        private static void Soft(LookProfileSO p)
        {
            p.displayName = "Yumuşak";
            p.keys = new[]
            {
                new LookKey
                {
                    sunElevationDeg = 30f, sunAzimuthDeg = 100f, sunColor = C("#FFE9CC"), sunIntensity = 1.6f, shadowStrength = 0.65f,
                    ambientSky = C("#B4C2CC"), ambientEquator = C("#B6B4A8"), ambientGround = C("#6A7258"),
                    skyBrightness = 1.5f, skyTop = C("#8FBAD8"), skyHorizon = C("#F3EFE4"), sunGlow = C("#FFE6C4"), cloudColor = C("#F7F4EE"), cloudCover = 0.62f,
                    hillColor = C("#8FA3A0"), fogColor = C("#E9E8DE"), fogDensity = 0.0065f
                }
            };
            p.tonemap = LookTonemap.Neutral;
            p.exposureEv = 0.1f; p.contrast = -4f; p.saturation = -12f; p.temperature = 3f;
            p.bloomIntensity = 0.45f; p.bloomThreshold = 0.95f; p.bloomScatter = 0.75f; p.vignette = 0.14f;
        }
    }
}
