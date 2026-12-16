using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Threading.Tasks;

namespace Greenkeeper.Pitch
{
    /// <summary>Pitch RT layers kept in the save (M.8) — the visual state the CPU grid cannot rebuild.</summary>
    public enum GpuLayer
    {
        /// <summary>RT_Pattern, RGHalf (4 B/px): mowing direction.</summary>
        Pattern = 1,
        /// <summary>RT_Paint mip 0, R8 (1 B/px): line paint.</summary>
        Paint = 2,
        /// <summary>RT_GrassState.R only, RHalf (2 B/px): today's fine cut edges (in-day saves only).</summary>
        GrassHeight = 3
    }

    public sealed class GpuLayerData
    {
        public GpuLayer Layer;
        public int Width;
        public int Height;
        public int BytesPerPixel;
        /// <summary>Tightly packed rows, GPU texel layout (row 0 = texture row 0).</summary>
        public byte[] Raw;
        /// <summary>Compressed size after the last Encode (debug HUD).</summary>
        public int EncodedLength;
    }

    /// <summary>Raw texel snapshot of the pitch RTs (M.8) — captured by PitchRenderBridge, visual only.</summary>
    public sealed class PitchGpuSnapshot
    {
        public readonly List<GpuLayerData> Layers = new List<GpuLayerData>();

        public GpuLayerData Get(GpuLayer layer)
        {
            for (int i = 0; i < Layers.Count; i++)
            {
                if (Layers[i].Layer == layer)
                {
                    return Layers[i];
                }
            }
            return null;
        }
    }

    /// <summary>
    /// Bit-exact compression of the GPU snapshot (M.8): per layer the texels
    /// are split into byte lanes (a half becomes lo/hi planes), each row is
    /// delta-coded left to right (smooth ramps and flat stripes turn into
    /// long zero runs) and the result is Deflated. Pure C#; runs on a worker
    /// thread at save time and in the main menu at load time.
    /// </summary>
    public static class GpuSnapshotCodec
    {
        private const uint Magic = 0x31555047; // "GPU1"
        private const int MaxSide = 8192;

        public static byte[] Encode(PitchGpuSnapshot snapshot, CompressionLevel level = CompressionLevel.Fastest)
        {
            int count = snapshot.Layers.Count;
            var encoded = new byte[count][];
            Parallel.For(0, count, i =>
            {
                GpuLayerData layer = snapshot.Layers[i];
                encoded[i] = Deflate(Filter(layer.Raw, layer.Width, layer.Height, layer.BytesPerPixel), level);
                layer.EncodedLength = encoded[i].Length;
            });

            using (var stream = new MemoryStream())
            using (var writer = new BinaryWriter(stream))
            {
                writer.Write(Magic);
                writer.Write(count);
                for (int i = 0; i < count; i++)
                {
                    GpuLayerData layer = snapshot.Layers[i];
                    writer.Write((int)layer.Layer);
                    writer.Write(layer.Width);
                    writer.Write(layer.Height);
                    writer.Write(layer.BytesPerPixel);
                    writer.Write(encoded[i].Length);
                    writer.Write(encoded[i]);
                }
                writer.Flush();
                return stream.ToArray();
            }
        }

        /// <summary>Returns false (no exception) on malformed data.</summary>
        public static bool TryDecode(byte[] data, out PitchGpuSnapshot snapshot)
        {
            snapshot = null;
            if (data == null)
            {
                return false;
            }
            try
            {
                using (var reader = new BinaryReader(new MemoryStream(data, false)))
                {
                    if (reader.ReadUInt32() != Magic)
                    {
                        return false;
                    }
                    int count = reader.ReadInt32();
                    if (count < 0 || count > 8)
                    {
                        return false;
                    }
                    var headers = new GpuLayerData[count];
                    var payloads = new byte[count][];
                    for (int i = 0; i < count; i++)
                    {
                        var layer = new GpuLayerData
                        {
                            Layer = (GpuLayer)reader.ReadInt32(),
                            Width = reader.ReadInt32(),
                            Height = reader.ReadInt32(),
                            BytesPerPixel = reader.ReadInt32()
                        };
                        int length = reader.ReadInt32();
                        if (layer.Width <= 0 || layer.Height <= 0 || layer.Width > MaxSide || layer.Height > MaxSide ||
                            layer.BytesPerPixel < 1 || layer.BytesPerPixel > 8 ||
                            length < 0 || length > data.Length - reader.BaseStream.Position)
                        {
                            return false;
                        }
                        layer.EncodedLength = length;
                        headers[i] = layer;
                        payloads[i] = reader.ReadBytes(length);
                    }
                    if (reader.BaseStream.Position != data.Length)
                    {
                        return false;
                    }

                    bool ok = true;
                    Parallel.For(0, count, i =>
                    {
                        GpuLayerData layer = headers[i];
                        int rawLength = layer.Width * layer.Height * layer.BytesPerPixel;
                        byte[] filtered = Inflate(payloads[i], rawLength);
                        if (filtered == null)
                        {
                            ok = false;
                            return;
                        }
                        layer.Raw = Unfilter(filtered, layer.Width, layer.Height, layer.BytesPerPixel);
                    });
                    if (!ok)
                    {
                        return false;
                    }
                    var result = new PitchGpuSnapshot();
                    result.Layers.AddRange(headers);
                    snapshot = result;
                    return true;
                }
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>Lane split + per-row horizontal delta (mod 256). Output length = input length.</summary>
        public static byte[] Filter(byte[] raw, int width, int height, int bytesPerPixel)
        {
            int pixels = width * height;
            if (raw == null || raw.Length != pixels * bytesPerPixel)
            {
                throw new ArgumentException("Raw size does not match the layer dimensions.");
            }
            var output = new byte[raw.Length];
            for (int lane = 0; lane < bytesPerPixel; lane++)
            {
                int planeBase = lane * pixels;
                for (int y = 0; y < height; y++)
                {
                    int row = y * width;
                    byte previous = 0;
                    for (int x = 0; x < width; x++)
                    {
                        byte value = raw[(row + x) * bytesPerPixel + lane];
                        output[planeBase + row + x] = (byte)(value - previous);
                        previous = value;
                    }
                }
            }
            return output;
        }

        public static byte[] Unfilter(byte[] filtered, int width, int height, int bytesPerPixel)
        {
            int pixels = width * height;
            var raw = new byte[filtered.Length];
            for (int lane = 0; lane < bytesPerPixel; lane++)
            {
                int planeBase = lane * pixels;
                for (int y = 0; y < height; y++)
                {
                    int row = y * width;
                    byte previous = 0;
                    for (int x = 0; x < width; x++)
                    {
                        byte value = (byte)(filtered[planeBase + row + x] + previous);
                        raw[(row + x) * bytesPerPixel + lane] = value;
                        previous = value;
                    }
                }
            }
            return raw;
        }

        private static byte[] Deflate(byte[] data, CompressionLevel level)
        {
            using (var output = new MemoryStream(data.Length / 16 + 64))
            {
                using (var deflate = new DeflateStream(output, level, leaveOpen: true))
                {
                    deflate.Write(data, 0, data.Length);
                }
                return output.ToArray();
            }
        }

        private static byte[] Inflate(byte[] data, int expectedLength)
        {
            var result = new byte[expectedLength];
            using (var deflate = new DeflateStream(new MemoryStream(data, false), CompressionMode.Decompress))
            {
                int total = 0;
                while (total < expectedLength)
                {
                    int read = deflate.Read(result, total, expectedLength - total);
                    if (read <= 0)
                    {
                        return null; // truncated
                    }
                    total += read;
                }
                // Anything beyond the expected size means the header lied.
                if (deflate.Read(new byte[1], 0, 1) != 0)
                {
                    return null;
                }
            }
            return result;
        }
    }
}
