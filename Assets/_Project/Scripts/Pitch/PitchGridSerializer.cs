using System;
using System.IO;
using Greenkeeper.Core;
using Unity.Collections;
using Unity.Mathematics;

namespace Greenkeeper.Pitch
{
    /// <summary>
    /// pitch.bin (TDD §9, M.8): the CPU grid as a small header plus one RLE'd
    /// byte plane per CellState byte (13 planes: height lo/hi, health,
    /// moisture, compaction, damage, paint, zone, patternX lo/hi, patternY
    /// lo/hi, regrowth). Fields are written explicitly — never raw struct
    /// memory, so padding never leaks in — and the round trip is
    /// byte-exact. Planar layout keeps runs long (most planes are nearly
    /// constant). Pure C#.
    /// </summary>
    public static class PitchGridSerializer
    {
        private const uint Magic = 0x31445247; // "GRD1"
        public const int PlaneCount = 13;

        public static byte[] Serialize(PitchGrid grid)
        {
            return Serialize(grid.Cells.ToArray(), grid.Width, grid.Height, grid.CellSize);
        }

        /// <summary>Serializes a cell copy (worker-thread save path: the live grid keeps changing).</summary>
        public static byte[] Serialize(CellState[] cells, int width, int height, float cellSize)
        {
            int count = width * height;
            if (cells == null || cells.Length != count)
            {
                throw new ArgumentException("Cell array does not match the grid size.");
            }
            var planes = new byte[PlaneCount][];
            for (int p = 0; p < PlaneCount; p++)
            {
                planes[p] = new byte[count];
            }
            for (int i = 0; i < count; i++)
            {
                CellState c = cells[i];
                planes[0][i] = (byte)(c.GrassHeightMm.value & 0xFF);
                planes[1][i] = (byte)(c.GrassHeightMm.value >> 8);
                planes[2][i] = c.Health;
                planes[3][i] = c.Moisture;
                planes[4][i] = c.Compaction;
                planes[5][i] = c.Damage;
                planes[6][i] = c.PaintCoverage;
                planes[7][i] = c.ZoneId;
                planes[8][i] = (byte)(c.PatternDirX.value & 0xFF);
                planes[9][i] = (byte)(c.PatternDirX.value >> 8);
                planes[10][i] = (byte)(c.PatternDirY.value & 0xFF);
                planes[11][i] = (byte)(c.PatternDirY.value >> 8);
                planes[12][i] = c.RegrowthNights;
            }

            using (var stream = new MemoryStream())
            using (var writer = new BinaryWriter(stream))
            {
                writer.Write(Magic);
                writer.Write(width);
                writer.Write(height);
                writer.Write(cellSize);
                writer.Write(PlaneCount);
                for (int p = 0; p < PlaneCount; p++)
                {
                    byte[] encoded = ByteRle.Encode(planes[p]);
                    writer.Write(encoded.Length);
                    writer.Write(encoded);
                }
                writer.Flush();
                return stream.ToArray();
            }
        }

        /// <summary>
        /// Overwrites <paramref name="grid"/>'s cells. The grid is only
        /// touched once the whole blob decoded; a size mismatch is reported,
        /// never resized (the stadium defines the grid).
        /// </summary>
        public static SaveLoadError TryDeserialize(byte[] data, PitchGrid grid)
        {
            if (!TryDecode(data, out int width, out int height, out float cellSize, out CellState[] cells, out SaveLoadError error))
            {
                return error;
            }
            if (width != grid.Width || height != grid.Height || Math.Abs(cellSize - grid.CellSize) > 1e-6f)
            {
                return SaveLoadError.StadiumMismatch;
            }
            NativeArray<CellState>.Copy(cells, grid.Cells);
            grid.MarkMoistureDirty();
            grid.MarkDamageDirty();
            return SaveLoadError.None;
        }

        /// <summary>Decodes without a target grid (validation in the menu, tests).</summary>
        public static bool TryDecode(byte[] data, out int width, out int height, out float cellSize,
            out CellState[] cells, out SaveLoadError error)
        {
            width = height = 0;
            cellSize = 0f;
            cells = null;
            error = SaveLoadError.InvalidData;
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
                    width = reader.ReadInt32();
                    height = reader.ReadInt32();
                    cellSize = reader.ReadSingle();
                    int planeCount = reader.ReadInt32();
                    if (width <= 0 || height <= 0 || width > 4096 || height > 4096 || planeCount != PlaneCount)
                    {
                        return false;
                    }
                    int count = width * height;
                    var planes = new byte[PlaneCount][];
                    for (int p = 0; p < PlaneCount; p++)
                    {
                        int length = reader.ReadInt32();
                        if (length < 0 || length > data.Length)
                        {
                            return false;
                        }
                        planes[p] = ByteRle.Decode(reader.ReadBytes(length), count);
                    }
                    if (reader.BaseStream.Position != data.Length)
                    {
                        return false;
                    }

                    cells = new CellState[count];
                    for (int i = 0; i < count; i++)
                    {
                        cells[i] = new CellState
                        {
                            GrassHeightMm = new half { value = (ushort)(planes[0][i] | (planes[1][i] << 8)) },
                            Health = planes[2][i],
                            Moisture = planes[3][i],
                            Compaction = planes[4][i],
                            Damage = planes[5][i],
                            PaintCoverage = planes[6][i],
                            ZoneId = planes[7][i],
                            PatternDirX = new half { value = (ushort)(planes[8][i] | (planes[9][i] << 8)) },
                            PatternDirY = new half { value = (ushort)(planes[10][i] | (planes[11][i] << 8)) },
                            RegrowthNights = planes[12][i]
                        };
                    }
                    error = SaveLoadError.None;
                    return true;
                }
            }
            catch (Exception)
            {
                cells = null;
                return false;
            }
        }

        /// <summary>Field-wise byte image of the grid (13 B/cell) — equality checks in tests and the debug HUD.</summary>
        public static byte[] FieldBytes(CellState[] cells)
        {
            var bytes = new byte[cells.Length * PlaneCount];
            for (int i = 0; i < cells.Length; i++)
            {
                CellState c = cells[i];
                int o = i * PlaneCount;
                bytes[o] = (byte)(c.GrassHeightMm.value & 0xFF);
                bytes[o + 1] = (byte)(c.GrassHeightMm.value >> 8);
                bytes[o + 2] = c.Health;
                bytes[o + 3] = c.Moisture;
                bytes[o + 4] = c.Compaction;
                bytes[o + 5] = c.Damage;
                bytes[o + 6] = c.PaintCoverage;
                bytes[o + 7] = c.ZoneId;
                bytes[o + 8] = (byte)(c.PatternDirX.value & 0xFF);
                bytes[o + 9] = (byte)(c.PatternDirX.value >> 8);
                bytes[o + 10] = (byte)(c.PatternDirY.value & 0xFF);
                bytes[o + 11] = (byte)(c.PatternDirY.value >> 8);
                bytes[o + 12] = c.RegrowthNights;
            }
            return bytes;
        }
    }
}
