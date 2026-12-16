using NUnit.Framework;
using UnityEngine;

namespace Greenkeeper.Tests
{
    /// <summary>
    /// GPU smoke test for the visual health/damage sync (M.6): raw CPU health
    /// and damage bytes (0-100, RG8) blitted through PitchDamageSync must land
    /// in G and A as value/100 — the GrassStateEncoding mapping — while R
    /// (mower height) and B (moisture) stay untouched (ColorMask GA).
    /// Requires a real graphics device (run batchmode WITHOUT -nographics).
    /// </summary>
    public class PitchDamageSyncTests
    {
        private const int Size = 8;

        [TestCase(70, 0, 0.7f, 0f)]
        [TestCase(40, 85, 0.4f, 0.85f)]
        [TestCase(100, 100, 1f, 1f)]
        public void Sync_WritesHealthToGreen_DamageToAlpha_Only(int health, int damage, float expectedG, float expectedA)
        {
            Shader shader = Shader.Find("Greenkeeper/PitchDamageSync");
            Assert.That(shader, Is.Not.Null, "Greenkeeper/PitchDamageSync shader not found.");
            var material = new Material(shader);

            var source = new Texture2D(Size, Size, TextureFormat.RG16, false, true)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            var bytes = new byte[Size * Size * 2];
            for (int i = 0; i < Size * Size; i++)
            {
                bytes[i * 2] = (byte)health;
                bytes[i * 2 + 1] = (byte)damage;
            }
            source.SetPixelData(bytes, 0);
            source.Apply(false);

            var target = new RenderTexture(Size, Size, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            target.Create();
            var readback = new Texture2D(Size, Size, TextureFormat.RGBA32, false, true);

            try
            {
                // Pre-existing grass state: height 0.7, health 0.3, moisture 0.5, damage 0.2.
                RenderTexture previous = RenderTexture.active;
                RenderTexture.active = target;
                GL.Clear(false, true, new Color(0.7f, 0.3f, 0.5f, 0.2f));
                RenderTexture.active = previous;

                Graphics.Blit(source, target, material);

                RenderTexture.active = target;
                readback.ReadPixels(new Rect(0, 0, Size, Size), 0, 0);
                readback.Apply();
                RenderTexture.active = previous;

                Color c = readback.GetPixel(Size / 2, Size / 2);
                Assert.That(c.g, Is.EqualTo(expectedG).Within(0.02f), "G must mirror CPU health / 100.");
                Assert.That(c.a, Is.EqualTo(expectedA).Within(0.02f), "A must mirror CPU damage / 100.");
                Assert.That(c.r, Is.EqualTo(0.7f).Within(0.02f), "R (mower height) must survive the sync.");
                Assert.That(c.b, Is.EqualTo(0.5f).Within(0.02f), "B (moisture) must survive the sync.");
            }
            finally
            {
                Object.DestroyImmediate(material);
                Object.DestroyImmediate(source);
                Object.DestroyImmediate(readback);
                target.Release();
                Object.DestroyImmediate(target);
            }
        }
    }
}
