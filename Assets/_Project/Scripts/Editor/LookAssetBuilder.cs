using Greenkeeper.Gameplay;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Greenkeeper.EditorTools
{
    /// <summary>
    /// Creates the look assets (M.10a) if they are missing: look profile, sky
    /// and surroundings materials, post-processing profile. Existing assets
    /// keep their tuned values.
    /// </summary>
    public static class LookAssetBuilder
    {
        public const string SkyMaterialPath = "Assets/_Project/Art/Materials/M_StadiumSky.mat";
        public const string GroundMaterialPath = "Assets/_Project/Art/Materials/M_StadiumGround.mat";
        public const string PostProfilePath = "Assets/_Project/Settings/Post_Stadium.asset";

        public const string ProfilePath = "Assets/_Project/Data/Look_Stadium.asset";

        public static void Ensure()
        {
            EnsureMaterial(SkyMaterialPath, "Greenkeeper/StadiumSky");
            EnsureMaterial(GroundMaterialPath, "Greenkeeper/StadiumGround");
            EnsurePostProfile();
            EnsureProfile(ProfilePath, StadiumDay);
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
            Add<Tonemapping>(profile).mode.Override(TonemappingMode.Neutral);
            Add<ColorAdjustments>(profile);
            Add<WhiteBalance>(profile);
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

        /// <summary>
        /// Warm golden morning and late afternoon, clear saturated noon, dusk
        /// that turns dark while the floodlights and a cool fill keep the
        /// pitch readable. The dusk warning starts at 0.875 (60 of 480 s).
        /// </summary>
        private static void StadiumDay(LookProfileSO p)
        {
            LookKey morning = new LookKey
            {
                time01 = 0f, sunElevationDeg = 21f, sunAzimuthDeg = 112f, sunColor = C("#FFDDB6"), sunIntensity = 2.65f, shadowStrength = 0.9f,
                ambientSky = C("#A9C0DA"), ambientEquator = C("#B6B6A8"), ambientGround = C("#62704C"),
                skyBrightness = 1.45f, skyTop = C("#4C92D8"), skyHorizon = C("#FFE3B4"), sunGlow = C("#FFBE70"), cloudColor = C("#FFF6E8"), cloudCover = 0.42f,
                hillColor = C("#7FA39A"), fogColor = C("#E6D8B4"), fogDensity = 0.0032f,
                exposureEv = 0.05f, contrast = 14f, saturation = 8f, temperature = 3f, bloomIntensity = 0.38f, vignette = 0.2f
            };
            LookKey noon = new LookKey
            {
                time01 = 0.44f, sunElevationDeg = 50f, sunAzimuthDeg = 165f, sunColor = C("#FFF0D6"), sunIntensity = 1.95f, shadowStrength = 0.95f,
                ambientSky = C("#93B4DC"), ambientEquator = C("#A2AEAC"), ambientGround = C("#4C5F40"),
                skyBrightness = 1.3f, skyTop = C("#2C74CC"), skyHorizon = C("#BFDCF0"), sunGlow = C("#FFF0D0"), cloudColor = C("#FFFFFF"), cloudCover = 0.36f,
                hillColor = C("#4F7A72"), fogColor = C("#C2DAE8"), fogDensity = 0.0022f,
                exposureEv = -0.05f, contrast = 20f, saturation = 8f, temperature = 0f, bloomIntensity = 0.2f, vignette = 0.16f
            };
            LookKey noonEnd = noon;
            noonEnd.time01 = 0.56f;
            noonEnd.sunAzimuthDeg = 195f;
            LookKey afternoon = morning;
            afternoon.time01 = 0.76f;
            afternoon.sunElevationDeg = 25f;
            afternoon.sunAzimuthDeg = 244f;
            LookKey golden = afternoon;
            golden.time01 = 0.86f;
            golden.sunElevationDeg = 14f;
            golden.sunAzimuthDeg = 258f;
            golden.sunColor = C("#FFC892");
            golden.skyHorizon = C("#FFD092");
            golden.fogColor = C("#E8C292");
            golden.sunGlow = C("#FFA250");
            LookKey dusk = new LookKey
            {
                time01 = 0.93f, sunElevationDeg = 8f, sunAzimuthDeg = 266f, sunColor = C("#FF9A64"), sunIntensity = 1.1f, shadowStrength = 0.75f,
                ambientSky = C("#7C90B8"), ambientEquator = C("#8C8890"), ambientGround = C("#4A5240"),
                skyBrightness = 0.85f, skyTop = C("#2E5290"), skyHorizon = C("#F09A6A"), sunGlow = C("#FF7A3C"), cloudColor = C("#E0A090"), cloudCover = 0.45f,
                hillColor = C("#4A5A6C"), fogColor = C("#C08E7C"), fogDensity = 0.004f,
                exposureEv = 0.05f, contrast = 12f, saturation = 6f, temperature = 2f, bloomIntensity = 0.45f, vignette = 0.24f, floodlights = 0.85f
            };
            LookKey night = new LookKey
            {
                time01 = 1f, sunElevationDeg = 5f, sunAzimuthDeg = 270f, sunColor = C("#C87860"), sunIntensity = 0.35f, shadowStrength = 0.6f,
                ambientSky = C("#6A80AC"), ambientEquator = C("#6C7488"), ambientGround = C("#3C463C"),
                skyBrightness = 0.42f, skyTop = C("#1C3468"), skyHorizon = C("#A8687C"), sunGlow = C("#D05A40"), cloudColor = C("#8C7A94"), cloudCover = 0.45f,
                hillColor = C("#33425C"), fogColor = C("#6C6480"), fogDensity = 0.0045f,
                exposureEv = 0.1f, contrast = 10f, saturation = 4f, temperature = -3f, bloomIntensity = 0.55f, vignette = 0.28f, floodlights = 1f
            };
            p.keys = new[] { morning, noon, noonEnd, afternoon, golden, dusk, night };
        }
    }
}
