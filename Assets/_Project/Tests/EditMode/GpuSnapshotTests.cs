using System.Diagnostics;
using Greenkeeper.Pitch;
using Greenkeeper.Tools;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Debug = UnityEngine.Debug;

namespace Greenkeeper.Tests
{
    /// <summary>
    /// M.8 GPU state in the save. Pure codec round trips, plus GPU smoke tests
    /// (real graphics device): capture → encode → decode → apply reproduces
    /// the RTs bit-exactly, the R restore leaves G/B/A alone, and a full-size
    /// "worst realistic" pitch (fully striped, every line painted, half the
    /// pitch cut today) fits the TDD §1.3 slot budget — the M.8a decision gate.
    /// </summary>
    public class GpuSnapshotTests
    {
        private const string StadiumPath = "Assets/_Project/Data/Stadium_Default.asset";
        private const string LinerPath = "Assets/_Project/Data/Tool_PushLiner.asset";
        private const string MowerPath = "Assets/_Project/Data/Tool_PushMower.asset";
        private const int SlotBudgetBytes = 5 * 1024 * 1024;

        // ---------- pure codec ----------

        [TestCase(1)]
        [TestCase(2)]
        [TestCase(4)]
        [TestCase(8)]
        public void Filter_Unfilter_RoundTrips(int bytesPerPixel)
        {
            var random = new System.Random(42 + bytesPerPixel);
            const int w = 37, h = 19;
            var raw = new byte[w * h * bytesPerPixel];
            random.NextBytes(raw);
            byte[] filtered = GpuSnapshotCodec.Filter(raw, w, h, bytesPerPixel);
            CollectionAssert.AreEqual(raw, GpuSnapshotCodec.Unfilter(filtered, w, h, bytesPerPixel));
        }

        [Test]
        public void Encode_Decode_RoundTrips_AllLayers()
        {
            PitchGpuSnapshot snapshot = RandomSnapshot(7);
            byte[] encoded = GpuSnapshotCodec.Encode(snapshot);
            Assert.IsTrue(GpuSnapshotCodec.TryDecode(encoded, out PitchGpuSnapshot decoded));
            Assert.AreEqual(snapshot.Layers.Count, decoded.Layers.Count);
            for (int i = 0; i < snapshot.Layers.Count; i++)
            {
                GpuLayerData a = snapshot.Layers[i];
                GpuLayerData b = decoded.Get(a.Layer);
                Assert.IsNotNull(b, a.Layer.ToString());
                Assert.AreEqual(a.Width, b.Width);
                Assert.AreEqual(a.Height, b.Height);
                Assert.AreEqual(a.BytesPerPixel, b.BytesPerPixel);
                CollectionAssert.AreEqual(a.Raw, b.Raw, a.Layer.ToString());
            }
        }

        [Test]
        public void Decode_RejectsDamagedData_WithoutThrowing()
        {
            byte[] encoded = GpuSnapshotCodec.Encode(RandomSnapshot(3));
            Assert.IsFalse(GpuSnapshotCodec.TryDecode(null, out _));
            Assert.IsFalse(GpuSnapshotCodec.TryDecode(new byte[3], out _));
            var truncated = new byte[encoded.Length - 10];
            System.Array.Copy(encoded, truncated, truncated.Length);
            Assert.IsFalse(GpuSnapshotCodec.TryDecode(truncated, out _));
            var flipped = (byte[])encoded.Clone();
            flipped[flipped.Length / 2] ^= 0x5A;
            Assert.DoesNotThrow(() => GpuSnapshotCodec.TryDecode(flipped, out _));
        }

        [Test]
        public void Compact_KeepsOnlyRedHalf()
        {
            var layer = new GpuLayerData { Layer = GpuLayer.GrassHeight, Width = 2, Height = 1, BytesPerPixel = 8,
                Raw = new byte[] { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16 } };
            var snapshot = new PitchGpuSnapshot();
            snapshot.Layers.Add(layer);
            PitchGpuSnapshotIO.Compact(snapshot);
            Assert.AreEqual(2, layer.BytesPerPixel);
            CollectionAssert.AreEqual(new byte[] { 1, 2, 9, 10 }, layer.Raw);
        }

        // ---------- GPU smoke ----------

        [Test]
        public void Capture_Apply_IsBitExact()
        {
            const int size = 128;
            RenderTexture pattern = CreateRt(size, RenderTextureFormat.RGHalf, false);
            RenderTexture paint = CreateRt(size * 2, RenderTextureFormat.R8, true);
            RenderTexture grass = CreateRt(size, RenderTextureFormat.ARGBHalf, false);
            RenderTexture pattern2 = CreateRt(size, RenderTextureFormat.RGHalf, false);
            RenderTexture paint2 = CreateRt(size * 2, RenderTextureFormat.R8, true);
            RenderTexture grass2 = CreateRt(size, RenderTextureFormat.ARGBHalf, false);
            var restore = new Material(Shader.Find("Greenkeeper/PitchChannelRestore"));
            try
            {
                // Arbitrary contents, including the half values a stamp can produce.
                PitchGpuSnapshot source = RandomHalfSnapshot(11, size);
                Assert.AreEqual(2, PitchGpuSnapshotIO.Apply(source, pattern, paint, null, restore));
                FillGrass(grass, 0.25f, 0.5f, 0.75f, 1f);

                PitchGpuSnapshot captured = PitchGpuSnapshotIO.Capture(pattern, paint, grass, true);
                CollectionAssert.AreEqual(source.Get(GpuLayer.Pattern).Raw, captured.Get(GpuLayer.Pattern).Raw, "pattern readback");
                CollectionAssert.AreEqual(source.Get(GpuLayer.Paint).Raw, captured.Get(GpuLayer.Paint).Raw, "paint readback");

                PitchGpuSnapshotIO.Compact(captured);
                Assert.IsTrue(GpuSnapshotCodec.TryDecode(GpuSnapshotCodec.Encode(captured), out PitchGpuSnapshot loaded));

                // Target grass state as the load-time re-seed leaves it: different R, other G/B/A.
                FillGrass(grass2, 0.9f, 0.1f, 0.2f, 0.3f);
                byte[] before = PitchGpuSnapshotIO.Capture(pattern2, paint2, grass2, true).Get(GpuLayer.GrassHeight).Raw;
                Assert.AreEqual(3, PitchGpuSnapshotIO.Apply(loaded, pattern2, paint2, grass2, restore));

                PitchGpuSnapshot after = PitchGpuSnapshotIO.Capture(pattern2, paint2, grass2, true);
                CollectionAssert.AreEqual(captured.Get(GpuLayer.Pattern).Raw, after.Get(GpuLayer.Pattern).Raw, "pattern");
                CollectionAssert.AreEqual(captured.Get(GpuLayer.Paint).Raw, after.Get(GpuLayer.Paint).Raw, "paint");
                byte[] rgba = after.Get(GpuLayer.GrassHeight).Raw;
                PitchGpuSnapshotIO.Compact(after);
                CollectionAssert.AreEqual(captured.Get(GpuLayer.GrassHeight).Raw, after.Get(GpuLayer.GrassHeight).Raw, "grass R");
                // G/B/A keep the re-seed's exact values (bytes 2..7 of every texel).
                for (int i = 0; i < rgba.Length; i++)
                {
                    if (i % 8 >= 2 && rgba[i] != before[i])
                    {
                        Assert.Fail($"G/B/A byte {i} changed by the R restore.");
                    }
                }
            }
            finally
            {
                Object.DestroyImmediate(restore);
                Release(pattern, paint, grass, pattern2, paint2, grass2);
            }
        }

        [Test]
        public void Capture_WithoutGrassDetail_HasNoHeightLayer()
        {
            RenderTexture pattern = CreateRt(16, RenderTextureFormat.RGHalf, false);
            RenderTexture paint = CreateRt(16, RenderTextureFormat.R8, true);
            RenderTexture grass = CreateRt(16, RenderTextureFormat.ARGBHalf, false);
            try
            {
                PitchGpuSnapshot s = PitchGpuSnapshotIO.Capture(pattern, paint, grass, false);
                Assert.IsNull(s.Get(GpuLayer.GrassHeight));
                Assert.IsNotNull(s.Get(GpuLayer.Pattern));
                Assert.IsNotNull(s.Get(GpuLayer.Paint));
            }
            finally
            {
                Release(pattern, paint, grass);
            }
        }

        /// <summary>
        /// Decision gate (M.8a): full-resolution RTs painted with the real
        /// brush the way the tools do — whole pitch striped, every FIFA line
        /// painted with a hand wobble, half the pitch cut today on top of a
        /// grid re-seed. The encoded GPU section plus the grid must fit 5 MB.
        /// </summary>
        [Test]
        public void RealisticFullPitch_FitsSlotBudget()
        {
            var stadium = AssetDatabase.LoadAssetAtPath<StadiumDefinitionSO>(StadiumPath);
            var liner = AssetDatabase.LoadAssetAtPath<LinerToolDefinitionSO>(LinerPath);
            var mower = AssetDatabase.LoadAssetAtPath<ToolDefinitionSO>(MowerPath);
            Assert.IsNotNull(stadium);
            Assert.IsNotNull(liner);
            Assert.IsNotNull(mower);

            PitchBounds bounds = PitchBounds.FromStadium(stadium);
            RenderTexture pattern = CreateRt(2048, RenderTextureFormat.RGHalf, false);
            RenderTexture paint = CreateRt(4096, RenderTextureFormat.R8, true);
            RenderTexture grass = CreateRt(2048, RenderTextureFormat.ARGBHalf, false);
            Mesh quad = PitchStampRenderer.CreateQuadMesh();
            var brushShader = Shader.Find("Greenkeeper/PitchBrush");
            Material alpha = BrushMaterial(brushShader, ColorWriteMask.Red | ColorWriteMask.Green, BlendOp.Add);
            Material paintMat = BrushMaterial(brushShader, ColorWriteMask.Red, BlendOp.Add);
            Material minMat = BrushMaterial(brushShader, ColorWriteMask.Red, BlendOp.Min);
            var block = new MaterialPropertyBlock();
            var cb = new CommandBuffer { name = "GpuSnapshotTests" };
            PitchGrid grid = PitchGrid.CreateCentered(stadium, Unity.Collections.Allocator.Persistent);
            try
            {
                // Night re-seed of the grass state from a real initial grid.
                PitchGridInitializer.Initialize(grid, stadium.ToInitParams());
                SeedGrass(grid, grass);

                // Mowing: boustrophedon stripes over the whole pitch, stamp spacing as MowerTool.
                float radius = mower.mowWidthM * 0.5f;
                float spacing = Mathf.Max(radius * 0.7f, 0.01f);
                float halfL = stadium.pitchLengthM * 0.5f, halfW = stadium.pitchWidthM * 0.5f;
                int stripe = 0;
                for (float z = -halfW; z <= halfW; z += mower.mowWidthM * 0.95f, stripe++)
                {
                    float dir = (stripe & 1) == 0 ? 1f : -1f;
                    bool cutToday = z < 0f; // half the pitch cut since the last night
                    cb.Clear();
                    for (float t = 0f; t <= stadium.pitchLengthM; t += spacing)
                    {
                        float x = dir > 0f ? -halfL + t : halfL - t;
                        var pos = new Vector3(x, 0f, z + Mathf.Sin(t * 0.3f) * 0.05f);
                        PitchStampRenderer.AppendStamp(cb, pattern, quad, alpha, block, new StampRequest
                        {
                            Target = PitchRenderTarget.Pattern, WorldPosition = pos, WorldRadius = radius,
                            Value = new Color(dir, 0f, 0f, 1f), Hardness = 0.8f,
                            Mask = ColorWriteMask.Red | ColorWriteMask.Green, BlendOp = BlendOp.Add
                        }, bounds);
                        if (cutToday)
                        {
                            PitchStampRenderer.AppendStamp(cb, grass, quad, minMat, block, new StampRequest
                            {
                                Target = PitchRenderTarget.GrassState, WorldPosition = pos, WorldRadius = radius,
                                Value = new Color(25f / 60f, 1f, 1f, 1f), Hardness = 0.9f,
                                Mask = ColorWriteMask.Red, BlendOp = BlendOp.Min
                            }, bounds);
                        }
                    }
                    Graphics.ExecuteCommandBuffer(cb);
                }

                // Painting: every ideal line, ~2.5 cm per frame, slight hand wobble.
                IdealLine[] lines = LineGeometry.Generate(stadium.pitchLengthM, stadium.pitchWidthM, 0.25f);
                float lineRadius = liner.lineWidthM * 0.5f;
                var random = new System.Random(5);
                foreach (IdealLine line in lines)
                {
                    cb.Clear();
                    for (int i = 1; i < line.Polyline.Length; i++)
                    {
                        Vector2 a = line.Polyline[i - 1], b = line.Polyline[i];
                        int steps = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(a, b) / 0.025f));
                        for (int s = 0; s < steps; s++)
                        {
                            Vector2 p = Vector2.Lerp(a, b, s / (float)steps);
                            float wobble = ((float)random.NextDouble() - 0.5f) * 0.02f;
                            PitchStampRenderer.AppendStamp(cb, paint, quad, paintMat, block, new StampRequest
                            {
                                Target = PitchRenderTarget.Paint, WorldPosition = new Vector3(p.x + wobble, 0f, p.y + wobble),
                                WorldRadius = lineRadius, Value = Color.white, Hardness = 0.95f, Mask = ColorWriteMask.Red
                            }, bounds);
                        }
                    }
                    Graphics.ExecuteCommandBuffer(cb);
                }

                var capture = Stopwatch.StartNew();
                PitchGpuSnapshot snapshot = PitchGpuSnapshotIO.Capture(pattern, paint, grass, true);
                capture.Stop();
                var encode = Stopwatch.StartNew();
                PitchGpuSnapshotIO.Compact(snapshot);
                byte[] encoded = GpuSnapshotCodec.Encode(snapshot);
                encode.Stop();
                byte[] gridBytes = PitchGridSerializer.Serialize(grid);
                var decode = Stopwatch.StartNew();
                Assert.IsTrue(GpuSnapshotCodec.TryDecode(encoded, out _));
                decode.Stop();

                int total = encoded.Length + gridBytes.Length;
                Debug.Log($"[M.8 gate] capture {capture.Elapsed.TotalMilliseconds:F1} ms, encode {encode.Elapsed.TotalMilliseconds:F1} ms, decode {decode.Elapsed.TotalMilliseconds:F1} ms | " +
                          $"pattern {Kb(snapshot.Get(GpuLayer.Pattern).EncodedLength)}, paint {Kb(snapshot.Get(GpuLayer.Paint).EncodedLength)}, " +
                          $"grassR {Kb(snapshot.Get(GpuLayer.GrassHeight).EncodedLength)}, grid {Kb(gridBytes.Length)} → total {Kb(total)}");
                Assert.LessOrEqual(total, SlotBudgetBytes, "GPU snapshot + grid exceed the 5 MB slot budget (TDD §1.3).");
            }
            finally
            {
                grid.Dispose();
                cb.Dispose();
                Object.DestroyImmediate(alpha);
                Object.DestroyImmediate(paintMat);
                Object.DestroyImmediate(minMat);
                Object.DestroyImmediate(quad);
                Release(pattern, paint, grass);
            }
        }

        // ---------- helpers ----------

        private static string Kb(int bytes) => $"{bytes / 1024f:F0} KB";

        private static Material BrushMaterial(Shader shader, ColorWriteMask mask, BlendOp op)
        {
            // Same state setup as PitchRenderBridge.GetMaterialForState.
            var material = new Material(shader);
            material.SetFloat("_ColorMask", (float)mask);
            material.SetFloat("_BlendOp", (float)op);
            material.SetFloat("_MinNeutral", op == BlendOp.Min ? 1f : 0f);
            return material;
        }

        private static void SeedGrass(PitchGrid grid, RenderTexture target)
        {
            // Same encoding + blit as PitchRenderBridge.SeedFromGrid.
            var seed = new Texture2D(grid.Width, grid.Height, TextureFormat.RGBA32, false, true) { wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[grid.CellCount];
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = GrassStateEncoding.Encode(grid.Cells[i]);
            }
            seed.SetPixels32(pixels);
            seed.Apply(false);
            Graphics.Blit(seed, target);
            Object.DestroyImmediate(seed);
        }

        private static RenderTexture CreateRt(int size, RenderTextureFormat format, bool mips)
        {
            var rt = new RenderTexture(size, size, 0, format, RenderTextureReadWrite.Linear)
            {
                useMipMap = mips,
                autoGenerateMips = false
            };
            rt.Create();
            var previous = RenderTexture.active;
            RenderTexture.active = rt;
            GL.Clear(false, true, Color.clear);
            RenderTexture.active = previous;
            return rt;
        }

        private static void FillGrass(RenderTexture rt, float r, float g, float b, float a)
        {
            var previous = RenderTexture.active;
            RenderTexture.active = rt;
            GL.Clear(false, true, new Color(r, g, b, a));
            RenderTexture.active = previous;
        }

        private static void Release(params RenderTexture[] rts)
        {
            RenderTexture.active = null;
            foreach (RenderTexture rt in rts)
            {
                rt.Release();
                Object.DestroyImmediate(rt);
            }
        }

        private static PitchGpuSnapshot RandomSnapshot(int seed)
        {
            var random = new System.Random(seed);
            var snapshot = new PitchGpuSnapshot();
            snapshot.Layers.Add(Layer(GpuLayer.Pattern, 64, 64, 4, random));
            snapshot.Layers.Add(Layer(GpuLayer.Paint, 128, 128, 1, random));
            snapshot.Layers.Add(Layer(GpuLayer.GrassHeight, 64, 64, 2, random));
            return snapshot;
        }

        /// <summary>Pattern/paint layers with valid finite half values (NaN payloads may not survive a copy).</summary>
        private static PitchGpuSnapshot RandomHalfSnapshot(int seed, int size)
        {
            var random = new System.Random(seed);
            var snapshot = new PitchGpuSnapshot();
            var pattern = new byte[size * size * 4];
            for (int i = 0; i < size * size * 2; i++)
            {
                ushort h = Mathf.FloatToHalf((float)(random.NextDouble() * 2.0 - 1.0));
                pattern[i * 2] = (byte)(h & 0xFF);
                pattern[i * 2 + 1] = (byte)(h >> 8);
            }
            snapshot.Layers.Add(new GpuLayerData { Layer = GpuLayer.Pattern, Width = size, Height = size, BytesPerPixel = 4, Raw = pattern });
            var paint = new byte[size * 2 * size * 2];
            random.NextBytes(paint);
            snapshot.Layers.Add(new GpuLayerData { Layer = GpuLayer.Paint, Width = size * 2, Height = size * 2, BytesPerPixel = 1, Raw = paint });
            return snapshot;
        }

        private static GpuLayerData Layer(GpuLayer kind, int w, int h, int bpp, System.Random random)
        {
            var raw = new byte[w * h * bpp];
            // Half random, half runs — exercises both literal and compressible paths.
            for (int i = 0; i < raw.Length; i++)
            {
                raw[i] = i % 97 < 48 ? (byte)random.Next(256) : (byte)(i / 500);
            }
            return new GpuLayerData { Layer = kind, Width = w, Height = h, BytesPerPixel = bpp, Raw = raw };
        }
    }
}
