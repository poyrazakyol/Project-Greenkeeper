using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.TextCore.Text;

namespace Greenkeeper.EditorTools
{
    /// <summary>
    /// Builds the UI's TextCore font assets from the TTFs in
    /// Assets/_Project/UI/Fonts (ART_DIRECTION §7.1). Each asset is a static
    /// SDF atlas holding <see cref="CharacterSet"/>, with Barlow Regular as the
    /// fallback. Static on purpose (M.10): a dynamic asset rasterises glyphs
    /// into itself while the editor plays, which left FA_*.asset modified in
    /// git after every session. A character outside the set is not drawn from
    /// these fonts: extend <see cref="SymbolSet"/> and run the menu item.
    /// Create-if-missing from the scene builder; the menu item rebuilds them.
    /// </summary>
    public static class UiFontAssetBuilder
    {
        public const string FontsDir = "Assets/_Project/UI/Fonts";

        /// <summary>Characters every UI font must render (own glyph or fallback).</summary>
        public const string TurkishSet = "ğĞıİşŞçÇöÖüÜâÂîÎûÛ";
        public const string SymbolSet = "₺×·—–−…“”‘’°±²§•\u00A0";

        /// <summary>Everything baked into each atlas: printable ASCII + Turkish + symbols.</summary>
        public static string CharacterSet
        {
            get
            {
                var set = new System.Text.StringBuilder();
                for (char c = ' '; c <= '~'; c++)
                {
                    set.Append(c);
                }
                return set.Append(TurkishSet).Append(SymbolSet).ToString();
            }
        }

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

        /// <summary>Characters of <see cref="CharacterSet"/> the source font has no glyph for.</summary>
        public static string MissingInSource(Font font)
        {
            if (font == null || FontEngine.LoadFontFace(font, SamplingPointSize) != FontEngineError.Success)
            {
                return CharacterSet;
            }
            var missing = new System.Text.StringBuilder();
            foreach (char c in CharacterSet)
            {
                if (!FontEngine.TryGetGlyphIndex(c, out uint glyph) || glyph == 0)
                {
                    missing.Append(c);
                }
            }
            return missing.ToString();
        }

        /// <summary>
        /// Rebuilds every asset in place; GUIDs (.meta) stay the same, so the
        /// theme's references stay valid.
        /// </summary>
        [MenuItem("Greenkeeper/UI/Build Font Assets")]
        public static void RebuildAll()
        {
            // CreateAsset over an existing path hands out a new GUID, so build
            // in a scratch folder and copy only the .asset contents across.
            AssetDatabase.CreateFolder(FontsDir, "Rebuild");
            string scratch = FontsDir + "/Rebuild/";
            foreach (Entry e in All)
            {
                string built = scratch + System.IO.Path.GetFileName(e.Asset);
                Create(e, built);
                AssetDatabase.SaveAssets();
                System.IO.File.Copy(built, e.Asset, true);
            }
            AssetDatabase.DeleteAsset(FontsDir + "/Rebuild");
            AssetDatabase.Refresh();
            LinkFallbacks();
        }

        /// <summary>Creates the missing font assets; existing ones are left untouched.</summary>
        public static void EnsureFontAssets()
        {
            bool created = false;
            foreach (Entry e in All)
            {
                if (AssetDatabase.LoadAssetAtPath<FontAsset>(e.Asset) == null)
                {
                    Create(e, e.Asset);
                    created = true;
                }
            }
            if (created)
            {
                LinkFallbacks();
            }
        }

        private static void LinkFallbacks()
        {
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

        private static void Create(Entry e, string path)
        {
            var font = AssetDatabase.LoadAssetAtPath<Font>(e.Ttf);
            if (font == null)
            {
                throw new System.InvalidOperationException($"UI font file missing: {e.Ttf}");
            }
            FontAsset asset = FontAsset.CreateFontAsset(font, SamplingPointSize, AtlasPadding, GlyphRenderMode.SDFAA,
                AtlasSize, AtlasSize, AtlasPopulationMode.Dynamic, false);
            if (asset == null)
            {
                throw new System.InvalidOperationException($"Font asset could not be created from {e.Ttf}.");
            }
            string name = System.IO.Path.GetFileNameWithoutExtension(e.Asset);
            asset.name = name;
            // Bake first, freeze second: only a dynamic asset accepts characters.
            string missing = MissingInSource(font);
            asset.TryAddCharacters(CharacterSet, out string unbaked, true);
            asset.atlasPopulationMode = AtlasPopulationMode.Static;
            foreach (char c in unbaked ?? "")
            {
                if (missing.IndexOf(c) < 0)
                {
                    throw new System.InvalidOperationException($"{name}: '{c}' does not fit the {AtlasSize} px atlas.");
                }
            }
            AssetDatabase.CreateAsset(asset, path);
            Texture2D atlas = asset.atlasTexture;
            atlas.name = name + " Atlas";
            AssetDatabase.AddObjectToAsset(atlas, asset);
            if (asset.material != null && !AssetDatabase.Contains(asset.material))
            {
                asset.material.name = name + " Material";
                AssetDatabase.AddObjectToAsset(asset.material, asset);
            }
            EditorUtility.SetDirty(asset);
            if (!string.IsNullOrEmpty(missing))
            {
                UnityEngine.Debug.Log($"[Greenkeeper] {name}: source font lacks \"{missing}\" (Barlow Regular fallback).");
            }
        }
    }
}
