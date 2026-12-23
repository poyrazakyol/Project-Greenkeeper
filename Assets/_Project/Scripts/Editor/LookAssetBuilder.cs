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
        /// Warm golden morning and late afternoon, clear saturated noon, a
        /// sunset that turns dark while a neutral fill (the floodlights) keeps
        /// lines, stripes and tools readable to the last second. The late
        /// ambient is warm-neutral on purpose: a blue one turns every shadow on
        /// grass teal. The dusk warning starts at 0.875 (60 of 480 s).
        /// </summary>
        private static void StadiumDay(LookProfileSO p)
        {
            LookKey morning = new LookKey
            {
                time01 = 0f, sunElevationDeg = 21f, sunAzimuthDeg = 112f, sunColor = C("#FFDDB6"),
                sunIntensity = 2.65f, shadowStrength = 0.9f, ambientSky = C("#B0BECC"), ambientEquator = C("#B6B6A8"),
                ambientGround = C("#62704C"), skyBrightness = 1.45f, skyTop = C("#4C92D8"), skyHorizon = C("#FFE3B4"),
                horizonFalloff = 4f, sunGlow = C("#FFBE70"), cloudColor = C("#FFF6E8"), cloudCover = 0.42f,
                hillColor = C("#7FA39A"), fogColor = C("#D9D2B4"), fogDensity = 0.0022f, exposureEv = 0.05f,
                contrast = 14f, saturation = 8f, temperature = 3f, bloomIntensity = 0.38f,
                vignette = 0.2f, floodlights = 0f,
            };
            LookKey noon = new LookKey
            {
                time01 = 0.44f, sunElevationDeg = 50f, sunAzimuthDeg = 165f, sunColor = C("#FFF0D6"),
                sunIntensity = 1.95f, shadowStrength = 0.95f, ambientSky = C("#A8B6C4"), ambientEquator = C("#AAB2AE"),
                ambientGround = C("#4C5F40"), skyBrightness = 1.3f, skyTop = C("#2C74CC"), skyHorizon = C("#BFDCF0"),
                horizonFalloff = 4f, sunGlow = C("#FFF0D0"), cloudColor = C("#FFFFFF"), cloudCover = 0.36f,
                hillColor = C("#4F7A72"), fogColor = C("#C2DAE8"), fogDensity = 0.0022f, exposureEv = -0.2f,
                contrast = 12f, saturation = 8f, temperature = 0f, bloomIntensity = 0.2f,
                vignette = 0.16f, floodlights = 0f,
            };
            LookKey noonEnd = new LookKey
            {
                time01 = 0.56f, sunElevationDeg = 50f, sunAzimuthDeg = 195f, sunColor = C("#FFF0D6"),
                sunIntensity = 1.95f, shadowStrength = 0.95f, ambientSky = C("#A8B6C4"), ambientEquator = C("#AAB2AE"),
                ambientGround = C("#4C5F40"), skyBrightness = 1.3f, skyTop = C("#2C74CC"), skyHorizon = C("#BFDCF0"),
                horizonFalloff = 4f, sunGlow = C("#FFF0D0"), cloudColor = C("#FFFFFF"), cloudCover = 0.36f,
                hillColor = C("#4F7A72"), fogColor = C("#C2DAE8"), fogDensity = 0.0022f, exposureEv = -0.2f,
                contrast = 12f, saturation = 8f, temperature = 0f, bloomIntensity = 0.2f,
                vignette = 0.16f, floodlights = 0f,
            };
            LookKey afternoon = new LookKey
            {
                time01 = 0.76f, sunElevationDeg = 25f, sunAzimuthDeg = 244f, sunColor = C("#FFDDB6"),
                sunIntensity = 2.65f, shadowStrength = 0.9f, ambientSky = C("#BAB9B4"), ambientEquator = C("#B6B6A8"),
                ambientGround = C("#62704C"), skyBrightness = 1.45f, skyTop = C("#4C92D8"), skyHorizon = C("#FFE3B4"),
                horizonFalloff = 4f, sunGlow = C("#FFBE70"), cloudColor = C("#FFF6E8"), cloudCover = 0.42f,
                hillColor = C("#7FA39A"), fogColor = C("#D9D2B4"), fogDensity = 0.0022f, exposureEv = 0.05f,
                contrast = 14f, saturation = 8f, temperature = 3f, bloomIntensity = 0.38f,
                vignette = 0.2f, floodlights = 0f,
            };
            LookKey golden = new LookKey
            {
                time01 = 0.86f, sunElevationDeg = 16f, sunAzimuthDeg = 258f, sunColor = C("#FFC892"),
                sunIntensity = 2.2f, shadowStrength = 0.8f, ambientSky = C("#BCB6AE"), ambientEquator = C("#BCB0A0"),
                ambientGround = C("#62704C"), skyBrightness = 1.45f, skyTop = C("#4C92D8"), skyHorizon = C("#FFD092"),
                horizonFalloff = 4f, sunGlow = C("#FFA250"), cloudColor = C("#FFF6E8"), cloudCover = 0.42f,
                hillColor = C("#7FA39A"), fogColor = C("#E8C292"), fogDensity = 0.0024f, exposureEv = 0.05f,
                contrast = 14f, saturation = 8f, temperature = 3f, bloomIntensity = 0.38f,
                vignette = 0.2f, floodlights = 0f,
            };
            LookKey dusk = new LookKey
            {
                time01 = 0.93f, sunElevationDeg = 12f, sunAzimuthDeg = 266f, sunColor = C("#FFC49A"),
                sunIntensity = 0.65f, shadowStrength = 0.45f, ambientSky = C("#B6AEA6"), ambientEquator = C("#A89E98"),
                ambientGround = C("#5C5E4A"), skyBrightness = 1.05f, skyTop = C("#3E72AC"), skyHorizon = C("#FFB07C"),
                horizonFalloff = 6.5f, sunGlow = C("#FF9450"), cloudColor = C("#F6B8A0"), cloudCover = 0.45f,
                hillColor = C("#6E7C86"), fogColor = C("#D8A88C"), fogDensity = 0.0026f, exposureEv = 0.25f,
                contrast = 10f, saturation = 6f, temperature = 2f, bloomIntensity = 0.4f,
                vignette = 0.18f, floodlights = 0.85f,
            };
            LookKey night = new LookKey
            {
                time01 = 1f, sunElevationDeg = 11f, sunAzimuthDeg = 270f, sunColor = C("#FFB890"),
                sunIntensity = 0.15f, shadowStrength = 0.35f, ambientSky = C("#A4A8AC"), ambientEquator = C("#948E8C"),
                ambientGround = C("#565A4A"), skyBrightness = 0.95f, skyTop = C("#35639A"), skyHorizon = C("#FFB286"),
                horizonFalloff = 9f, sunGlow = C("#FF8E50"), cloudColor = C("#E0AC9C"), cloudCover = 0.45f,
                hillColor = C("#5A6E78"), fogColor = C("#B4948A"), fogDensity = 0.0026f, exposureEv = 0.4f,
                contrast = 6f, saturation = 4f, temperature = 2f, bloomIntensity = 0.4f,
                vignette = 0.18f, floodlights = 1f,
            };
            p.keys = new[] { morning, noon, noonEnd, afternoon, golden, dusk, night };
        }
    }
}
