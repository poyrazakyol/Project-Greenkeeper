using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.TextCore.Text;

namespace Greenkeeper.EditorTools
{
    /// <summary>
    /// M.9-UI: builds the UI's dynamic TextCore font assets from the TTFs in
    /// Assets/_Project/UI/Fonts (ART_DIRECTION §7.1). Each asset is SDF,
    /// dynamic, multi-atlas, pre-filled with ASCII + the Turkish set + the
    /// symbols the screens use, and falls back to Barlow Regular for any
    /// glyph its own file lacks (Caveat has no ₺). Create-if-missing from
    /// the scene builder; the menu item rebuilds them.
    /// </summary>
    public static class UiFontAssetBuilder
    {
        public const string FontsDir = "Assets/_Project/UI/Fonts";

        /// <summary>Characters every UI font must render (own glyph or fallback).</summary>
        public const string TurkishSet = "ğĞıİşŞçÇöÖüÜâÂîÎûÛ";
        public const string SymbolSet = "₺×·—–…“”‘’°%";

        public readonly struct Entry
        {
            public readonly string Ttf;
            public readonly string Asset;

            public Entry(string ttf, string asset)
            {
                Ttf = FontsDir + "/" + ttf;
                Asset = FontsDir + "/" + asset;
            }
        }

        public static readonly Entry BarlowRegular = new Entry("Barlow/Barlow-Regular.ttf", "FA_Barlow-Regular.asset");
        public static readonly Entry BarlowSemiBold = new Entry("Barlow/Barlow-SemiBold.ttf", "FA_Barlow-SemiBold.asset");
        public static readonly Entry CondensedSemiBold = new Entry("Barlow_Condensed/BarlowCondensed-SemiBold.ttf", "FA_BarlowCondensed-SemiBold.asset");
        public static readonly Entry CondensedBold = new Entry("Barlow_Condensed/BarlowCondensed-Bold.ttf", "FA_BarlowCondensed-Bold.asset");
        public static readonly Entry CondensedExtraBold = new Entry("Barlow_Condensed/BarlowCondensed-ExtraBold.ttf", "FA_BarlowCondensed-ExtraBold.asset");
        public static readonly Entry CaveatSemiBold = new Entry("Caveat/Caveat-SemiBold.ttf", "FA_Caveat-SemiBold.asset");

        /// <summary>Barlow Regular first: it is every other asset's fallback.</summary>
        public static readonly Entry[] All =
        {
            BarlowRegular, BarlowSemiBold, CondensedSemiBold, CondensedBold, CondensedExtraBold, CaveatSemiBold,
        };

        private const int SamplingPointSize = 72;
        private const int AtlasPadding = 8;
        private const int AtlasSize = 1024;

        /// <summary>
        /// Characters of <see cref="TurkishSet"/> + <see cref="SymbolSet"/> the
        /// source font has no glyph for (checked on the TTF itself, so the
        /// dynamic asset is not touched).
        /// </summary>
        public static string MissingInSource(Font font)
        {
            if (font == null || FontEngine.LoadFontFace(font, SamplingPointSize) != FontEngineError.Success)
            {
                return TurkishSet + SymbolSet;
            }
            var missing = new System.Text.StringBuilder();
            foreach (char c in TurkishSet + SymbolSet)
            {
                if (!FontEngine.TryGetGlyphIndex(c, out uint glyph) || glyph == 0)
                {
                    missing.Append(c);
                }
            }
            return missing.ToString();
        }

        [MenuItem("Greenkeeper/UI/Build Font Assets")]
        public static void RebuildAll()
        {
            foreach (Entry e in All)
            {
                if (AssetDatabase.LoadAssetAtPath<FontAsset>(e.Asset) != null)
                {
                    AssetDatabase.DeleteAsset(e.Asset);
                }
            }
            EnsureFontAssets();
        }

        /// <summary>Creates the missing font assets; existing ones are left untouched.</summary>
        public static void EnsureFontAssets()
        {
            bool created = false;
            foreach (Entry e in All)
            {
                if (AssetDatabase.LoadAssetAtPath<FontAsset>(e.Asset) == null)
                {
                    Create(e);
                    created = true;
                }
            }
            if (!created)
            {
                return;
            }
            var fallback = AssetDatabase.LoadAssetAtPath<FontAsset>(BarlowRegular.Asset);
            foreach (Entry e in All)
            {
                var asset = AssetDatabase.LoadAssetAtPath<FontAsset>(e.Asset);
                if (asset == null || asset == fallback)
                {
                    continue;
                }
                asset.fallbackFontAssetTable = new List<FontAsset> { fallback };
                EditorUtility.SetDirty(asset);
            }
            AssetDatabase.SaveAssets();
        }

        private static void Create(Entry e)
        {
            var font = AssetDatabase.LoadAssetAtPath<Font>(e.Ttf);
            if (font == null)
            {
                throw new System.InvalidOperationException($"UI font file missing: {e.Ttf}");
            }
            FontAsset asset = FontAsset.CreateFontAsset(font, SamplingPointSize, AtlasPadding, GlyphRenderMode.SDFAA,
                AtlasSize, AtlasSize, AtlasPopulationMode.Dynamic, true);
            if (asset == null)
            {
                throw new System.InvalidOperationException($"Font asset could not be created from {e.Ttf}.");
            }
            string name = System.IO.Path.GetFileNameWithoutExtension(e.Asset);
            asset.name = name;
            AssetDatabase.CreateAsset(asset, e.Asset);
            // Dynamic: glyphs are rasterised from the TTF on demand (an editor
            // prefill is not persisted, and Clear Dynamic Data On Build drops
            // play-time glyphs from builds). Coverage is checked on the source.
            string missing = MissingInSource(font);
            Texture2D[] atlases = asset.atlasTextures;
            for (int i = 0; i < atlases.Length; i++)
            {
                if (atlases[i] != null && !AssetDatabase.Contains(atlases[i]))
                {
                    atlases[i].name = name + " Atlas" + (i == 0 ? "" : " " + i);
                    AssetDatabase.AddObjectToAsset(atlases[i], asset);
                }
            }
            if (asset.material != null && !AssetDatabase.Contains(asset.material))
            {
                asset.material.name = name + " Material";
                AssetDatabase.AddObjectToAsset(asset.material, asset);
            }
            // Keep the repo clean: glyphs added while playing in the editor are dropped on build.
            var so = new SerializedObject(asset);
            SerializedProperty clear = so.FindProperty("m_ClearDynamicDataOnBuild");
            if (clear != null)
            {
                clear.boolValue = true;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            EditorUtility.SetDirty(asset);
            if (!string.IsNullOrEmpty(missing))
            {
                UnityEngine.Debug.Log($"[Greenkeeper] {name}: source font lacks \"{missing}\" (Barlow Regular fallback).");
            }
        }
    }
}
