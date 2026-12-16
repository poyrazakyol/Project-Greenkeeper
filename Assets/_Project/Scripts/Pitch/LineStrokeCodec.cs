using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Greenkeeper.Pitch
{
    /// <summary>
    /// Liner stroke record for the save (M.8): every point as raw float32,
    /// lossless. 📌 TDD §9 asks for Douglas-Peucker simplification, but the
    /// line score is computed from these points — a simplified record would
    /// grade differently after loading. Stroke pruning is an M.9 item.
    /// </summary>
    public static class LineStrokeCodec
    {
        private const uint Magic = 0x314B5253; // "SRK1"
        private const int MaxPointsPerStroke = 10_000_000;

        public static byte[] Encode(IReadOnlyList<LineStroke> strokes)
        {
            using (var stream = new MemoryStream())
            using (var writer = new BinaryWriter(stream))
            {
                writer.Write(Magic);
                int count = strokes != null ? strokes.Count : 0;
                writer.Write(count);
                for (int s = 0; s < count; s++)
                {
                    List<Vector2> points = strokes[s].Points;
                    writer.Write(points.Count);
                    for (int i = 0; i < points.Count; i++)
                    {
                        writer.Write(points[i].x);
                        writer.Write(points[i].y);
                    }
                }
                writer.Flush();
                return stream.ToArray();
            }
        }

        /// <summary>Returns false (no exception) on malformed data.</summary>
        public static bool TryDecode(byte[] data, out List<LineStroke> strokes)
        {
            strokes = null;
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
                    if (count < 0 || count > data.Length)
                    {
                        return false;
                    }
                    var result = new List<LineStroke>(count);
                    for (int s = 0; s < count; s++)
                    {
                        int pointCount = reader.ReadInt32();
                        long remaining = data.Length - reader.BaseStream.Position;
                        if (pointCount < 0 || pointCount > MaxPointsPerStroke || pointCount * 8L > remaining)
                        {
                            return false;
                        }
                        var stroke = new LineStroke();
                        stroke.Points.Capacity = pointCount;
                        for (int i = 0; i < pointCount; i++)
                        {
                            float x = reader.ReadSingle();
                            float y = reader.ReadSingle();
                            stroke.Points.Add(new Vector2(x, y));
                        }
                        result.Add(stroke);
                    }
                    if (reader.BaseStream.Position != data.Length)
                    {
                        return false;
                    }
                    strokes = result;
                    return true;
                }
            }
            catch (Exception)
            {
                return false;
            }
        }
    }
}
