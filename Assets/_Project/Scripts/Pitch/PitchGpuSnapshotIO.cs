using System;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Rendering;

namespace Greenkeeper.Pitch
{
    /// <summary>
    /// GPU side of the save (M.8). 📌 TDD §9 says RTs are not saved and §3.1
    /// allows readback only for inspection; the stripe pattern, the player's
    /// own paint and today's fine cut edges exist only on the GPU (see the
    /// M.8 inventory in PROGRESS), so they are read back at save time and
    /// written back at load — visual data only, logic never reads it.
    /// Static and RT-parameterised so GPU smoke tests run without a scene.
    /// </summary>
    public static class PitchGpuSnapshotIO
    {
        /// <summary>
        /// Synchronous readback (one main-thread stall). The grass state
        /// layer is captured as full RGBAHalf (8 B/px); <see cref="Compact"/>
        /// strips it to R on a worker thread.
        /// </summary>
        public static PitchGpuSnapshot Capture(RenderTexture pattern, RenderTexture paint,
            RenderTexture grassState, bool includeGrassHeight)
        {
            var snapshot = new PitchGpuSnapshot();
            snapshot.Layers.Add(Read(pattern, GpuLayer.Pattern, TextureFormat.RGHalf, 4));
            snapshot.Layers.Add(Read(paint, GpuLayer.Paint, TextureFormat.R8, 1));
            if (includeGrassHeight && grassState != null)
            {
                snapshot.Layers.Add(Read(grassState, GpuLayer.GrassHeight, TextureFormat.RGBAHalf, 8));
            }
            return snapshot;
        }

        /// <summary>Reduces a captured RGBAHalf grass layer to its R half (2 B/px). Thread-safe, pure.</summary>
        public static void Compact(PitchGpuSnapshot snapshot)
        {
            GpuLayerData layer = snapshot.Get(GpuLayer.GrassHeight);
            if (layer == null || layer.BytesPerPixel != 8)
            {
                return;
            }
            int pixels = layer.Width * layer.Height;
            var r = new byte[pixels * 2];
            for (int i = 0; i < pixels; i++)
            {
                r[i * 2] = layer.Raw[i * 8];
                r[i * 2 + 1] = layer.Raw[i * 8 + 1];
            }
            layer.Raw = r;
            layer.BytesPerPixel = 2;
        }

        /// <summary>
        /// Writes the snapshot into the RTs: Pattern and Paint mip 0 by
        /// CopyTexture (bit-exact), the grass height through the ColorMask-R
        /// restore shader. Layers whose size/format do not match are skipped
        /// with a warning (visual only — never fatal). Returns the number of
        /// layers applied. Paint mips must be rebuilt by the caller.
        /// </summary>
        public static int Apply(PitchGpuSnapshot snapshot, RenderTexture pattern, RenderTexture paint,
            RenderTexture grassState, Material channelRestore)
        {
            int applied = 0;
            if (snapshot == null)
            {
                return 0;
            }
            foreach (GpuLayerData layer in snapshot.Layers)
            {
                switch (layer.Layer)
                {
                    case GpuLayer.Pattern:
                        applied += Copy(layer, pattern, TextureFormat.RGHalf, 4) ? 1 : 0;
                        break;
                    case GpuLayer.Paint:
                        applied += Copy(layer, paint, TextureFormat.R8, 1) ? 1 : 0;
                        break;
                    case GpuLayer.GrassHeight:
                        applied += RestoreChannel(layer, grassState, channelRestore) ? 1 : 0;
                        break;
                }
            }
            return applied;
        }

        private static GpuLayerData Read(RenderTexture rt, GpuLayer layer, TextureFormat format, int bytesPerPixel)
        {
            AsyncGPUReadbackRequest request = AsyncGPUReadback.Request(rt, 0, format);
            request.WaitForCompletion();
            if (request.hasError)
            {
                throw new InvalidOperationException($"GPU readback of {rt.name} failed.");
            }
            NativeArray<byte> data = request.GetData<byte>();
            if (data.Length != rt.width * rt.height * bytesPerPixel)
            {
                throw new InvalidOperationException($"GPU readback of {rt.name}: unexpected size {data.Length}.");
            }
            return new GpuLayerData
            {
                Layer = layer,
                Width = rt.width,
                Height = rt.height,
                BytesPerPixel = bytesPerPixel,
                Raw = data.ToArray()
            };
        }

        private static bool Matches(GpuLayerData layer, RenderTexture target, int bytesPerPixel)
        {
            bool ok = target != null && layer.Raw != null && layer.Width == target.width &&
                      layer.Height == target.height && layer.BytesPerPixel == bytesPerPixel &&
                      layer.Raw.Length == layer.Width * layer.Height * bytesPerPixel;
            if (!ok)
            {
                Debug.LogWarning($"[Save] GPU layer {layer.Layer} ({layer.Width}x{layer.Height}, {layer.BytesPerPixel} B/px) does not match the RT — skipped, the grid rebuild stays.");
            }
            return ok;
        }

        private static bool Copy(GpuLayerData layer, RenderTexture target, TextureFormat format, int bytesPerPixel)
        {
            if (!Matches(layer, target, bytesPerPixel))
            {
                return false;
            }
            Texture2D source = Upload(layer, format);
            Graphics.CopyTexture(source, 0, 0, target, 0, 0);
            DestroyObject(source);
            return true;
        }

        private static bool RestoreChannel(GpuLayerData layer, RenderTexture target, Material channelRestore)
        {
            if (channelRestore == null || !Matches(layer, target, 2))
            {
                return false;
            }
            Texture2D source = Upload(layer, TextureFormat.RHalf);
            Graphics.Blit(source, target, channelRestore);
            DestroyObject(source);
            return true;
        }

        private static Texture2D Upload(GpuLayerData layer, TextureFormat format)
        {
            var texture = new Texture2D(layer.Width, layer.Height, format, false, true)
            {
                name = "SaveRestore_" + layer.Layer,
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
            texture.SetPixelData(layer.Raw, 0);
            texture.Apply(false);
            return texture;
        }

        private static void DestroyObject(UnityEngine.Object obj)
        {
            if (Application.isPlaying)
            {
                UnityEngine.Object.Destroy(obj);
            }
            else
            {
                UnityEngine.Object.DestroyImmediate(obj);
            }
        }
    }
}
