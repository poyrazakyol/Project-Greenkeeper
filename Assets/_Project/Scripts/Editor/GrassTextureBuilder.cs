using System.IO;
using UnityEditor;
using UnityEngine;

namespace Greenkeeper.EditorTools
{
    /// <summary>
    /// Draws the tileable top-down turf texture (M.10a) used under short
    /// grass: thousands of small overlapping blades with a depth buffer.
    /// RG = normal XZ, B = brightness (mean 0.5). Deterministic; built once,
    /// "Greenkeeper/Art/Build Grass Texture" redraws it.
    /// </summary>
    public static class GrassTextureBuilder
    {
        public const string TexturePath = "Assets/_Project/Art/Materials/T_GrassDetail_Data.png";
        private const int Size = 1024;
        private const int BladeCount = 52000;

        public static Texture2D Ensure()
        {
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(TexturePath);
            return texture != null ? texture : Build();
        }

        [MenuItem("Greenkeeper/Art/Build Grass Texture")]
        public static Texture2D Build()
        {
            Color[] pixels = Draw();
            var texture = new Texture2D(Size, Size, TextureFormat.RGB24, false, true);
            texture.SetPixels(pixels);
            File.WriteAllBytes(Path.GetFullPath(TexturePath), texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(TexturePath);
            var importer = (TextureImporter)AssetImporter.GetAtPath(TexturePath);
            importer.sRGBTexture = false;
            importer.anisoLevel = 8;
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.filterMode = FilterMode.Trilinear;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(TexturePath);
        }

        private static Color[] Draw()
        {
            var random = new System.Random(4711);
            float Next(float min, float max) => min + (float)random.NextDouble() * (max - min);
            var depth = new float[Size * Size];
            var shade = new float[Size * Size];
            var normal = new Vector2[Size * Size];
            for (int i = 0; i < depth.Length; i++)
            {
                depth[i] = -1f;
            }
            for (int b = 0; b < BladeCount; b++)
            {
                float x0 = Next(0f, Size), y0 = Next(0f, Size);
                float angle = Next(0f, Mathf.PI * 2f), curve = Next(-0.6f, 0.6f);
                float length = Next(20f, 46f), halfWidth = Next(1.4f, 2.7f);
                float level = Next(0f, 1f), tone = Next(-0.13f, 0.13f);
                int steps = Mathf.CeilToInt(length * 1.4f);
                float x = x0, y = y0;
                for (int s = 0; s < steps; s++)
                {
                    float t = s / (float)steps;
                    float a = angle + curve * t;
                    var along = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                    var across = new Vector2(-along.y, along.x);
                    x += along.x * length / steps;
                    y += along.y * length / steps;
                    float w = halfWidth * (1f - t * t * 0.85f);
                    float z = level + t * 0.35f;
                    for (float o = -w; o <= w; o += 0.7f)
                    {
                        int px = (Mathf.FloorToInt(x + across.x * o) % Size + Size) % Size;
                        int py = (Mathf.FloorToInt(y + across.y * o) % Size + Size) % Size;
                        int i = py * Size + px;
                        if (z < depth[i])
                        {
                            continue;
                        }
                        float side = o / Mathf.Max(w, 0.5f);
                        depth[i] = z;
                        normal[i] = across * (side * 0.7f) - along * 0.3f;
                        // Upper blades and tips catch light, a soft crease runs along the middle.
                        shade[i] = (z - 0.8f) * 0.55f + tone + t * 0.1f - (1f - Mathf.Abs(side)) * 0.05f;
                    }
                }
            }
            float mean = 0f;
            Vector2 meanNormal = Vector2.zero;
            for (int i = 0; i < shade.Length; i++)
            {
                mean += shade[i] / shade.Length;
                meanNormal += normal[i] / shade.Length;
            }
            var pixels = new Color[Size * Size];
            for (int i = 0; i < pixels.Length; i++)
            {
                Vector2 n = normal[i] - meanNormal;
                pixels[i] = new Color(0.5f + n.x * 0.5f, 0.5f + n.y * 0.5f, Mathf.Clamp01(0.5f + (shade[i] - mean) * 0.9f));
            }
            return pixels;
        }
    }
}
