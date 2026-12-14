using System.Collections.Generic;
using Greenkeeper.Core;
using Greenkeeper.Pitch;
using Unity.Mathematics;
using UnityEngine;

namespace Greenkeeper.Gameplay
{
    /// <summary>
    /// Simulated match damage (TDD §7, M.5a). Pure and seeded: the same grid,
    /// parameters and seed always write the identical damage (EditMode tested).
    /// Two layers, both scaled by the zone density field and by the
    /// kick-off conditions of each cell (wet ground, long grass):
    ///   1) wear  — low/medium damage over the whole pitch (mud tint);
    ///   2) divots — seeded Poisson-disk (dart throwing) points stamped as
    ///      small discs above the bald threshold (blades culled, soil shows).
    /// Writes ONLY CellState.Damage, only inside the pitch mask, and only
    /// upwards (clamped at 100). Reads the CPU grid; never a GPU texture.
    /// </summary>
    public static class MatchDamageGenerator
    {
        public static MatchDamageReport Apply(PitchGrid grid, bool[] pitchMask, in MatchDamageParams p, uint seed)
        {
            int count = grid.CellCount;
            var cells = new CellState[count];
            grid.Cells.CopyTo(cells);

            var density = new float[count];
            var condition = new float[count];
            var damage = new int[count];
            int pitchCells = 0;
            double wetSum = 0.0;
            double longSum = 0.0;

            for (int y = 0; y < grid.Height; y++)
            {
                for (int x = 0; x < grid.Width; x++)
                {
                    int i = grid.IndexOf(x, y);
                    damage[i] = cells[i].Damage;
                    if (!pitchMask[i])
                    {
                        continue;
                    }
                    Vector3 c = grid.CellToWorldCenter(x, y);
                    float wet = MatchDamageZones.WetMultiplier(cells[i].Moisture, p);
                    float longGrass = MatchDamageZones.LongGrassMultiplier((float)cells[i].GrassHeightMm, p);
                    density[i] = MatchDamageZones.Density(c.x, c.z, p);
                    condition[i] = wet * longGrass;
                    wetSum += wet;
                    longSum += longGrass;
                    pitchCells++;
                }
            }

            uint safeSeed = seed == 0 ? 1u : seed;

            // 1) Wear.
            for (int i = 0; i < count; i++)
            {
                if (!pitchMask[i])
                {
                    continue;
                }
                float jitter = 1f + p.WearJitter * (Hash01((uint)i, safeSeed) * 2f - 1f);
                float wear = p.WearMax * p.Intensity * density[i] * condition[i] * jitter;
                damage[i] += (int)math.round(math.max(0f, wear));
            }

            // 2) Divots — dart throwing with a minimum spacing (Poisson disk).
            // Acceptance ∝ density × condition, normalised by the largest
            // possible product, so wet / long-grass areas keep more darts.
            int divots = 0;
            var rng = new Unity.Mathematics.Random(safeSeed);
            float halfLength = p.PitchLengthM * 0.5f;
            float halfWidth = p.PitchWidthM * 0.5f;
            float maxAccept = math.max(1e-4f, math.max(1f, p.WetMaxMultiplier) * math.max(1f, p.LongGrassMaxMultiplier));
            int attempts = (int)math.round(p.DivotAttempts * p.Intensity);
            float spacing = math.max(0.01f, p.DivotMinSpacingM);
            var buckets = new Dictionary<long, List<Vector2>>();
            int damageMax = math.max(p.DivotDamageMin, p.DivotDamageMax);

            for (int a = 0; a < attempts; a++)
            {
                // Fixed draw count per attempt keeps the stream aligned.
                float px = rng.NextFloat(-halfLength, halfLength);
                float pz = rng.NextFloat(-halfWidth, halfWidth);
                float roll = rng.NextFloat();
                int value = rng.NextInt(p.DivotDamageMin, damageMax + 1);

                if (!grid.TryWorldToCell(new Vector3(px, 0f, pz), out int cx, out int cy))
                {
                    continue;
                }
                int ci = grid.IndexOf(cx, cy);
                if (!pitchMask[ci] || roll >= density[ci] * condition[ci] / maxAccept)
                {
                    continue;
                }
                var point = new Vector2(px, pz);
                if (TooClose(buckets, point, spacing))
                {
                    continue;
                }
                AddToBucket(buckets, point, spacing);
                StampDisc(grid, pitchMask, damage, point, p.DivotRadiusM, value);
                divots++;
            }

            // Write back (only upwards, clamped) + statistics.
            int damagedCells = 0;
            int baldCells = 0;
            long addedSum = 0;
            for (int i = 0; i < count; i++)
            {
                if (!pitchMask[i])
                {
                    continue;
                }
                int before = cells[i].Damage;
                int after = math.clamp(damage[i], before, 100);
                if (after > before)
                {
                    damagedCells++;
                    addedSum += after - before;
                }
                if (after > p.BaldThreshold)
                {
                    baldCells++;
                }
                cells[i].Damage = (byte)after;
            }
            grid.Cells.CopyFrom(cells);

            return new MatchDamageReport
            {
                DivotCount = divots,
                DamagedCellCount = damagedCells,
                BaldCellCount = baldCells,
                AddedDamageAvg = pitchCells > 0 ? addedSum / (float)pitchCells : 0f,
                WetBoostAvg = pitchCells > 0 ? (float)(wetSum / pitchCells) : 1f,
                LongGrassBoostAvg = pitchCells > 0 ? (float)(longSum / pitchCells) : 1f,
                BaldRatio = pitchCells > 0 ? baldCells / (float)pitchCells : 0f
            };
        }

        private static void StampDisc(PitchGrid grid, bool[] mask, int[] damage, Vector2 centre, float radiusM, int value)
        {
            float r2 = radiusM * radiusM;
            int minX = Mathf.FloorToInt((centre.x - radiusM - grid.WorldOrigin.x) / grid.CellSize);
            int maxX = Mathf.FloorToInt((centre.x + radiusM - grid.WorldOrigin.x) / grid.CellSize);
            int minY = Mathf.FloorToInt((centre.y - radiusM - grid.WorldOrigin.y) / grid.CellSize);
            int maxY = Mathf.FloorToInt((centre.y + radiusM - grid.WorldOrigin.y) / grid.CellSize);
            bool any = false;
            for (int y = math.max(0, minY); y <= math.min(grid.Height - 1, maxY); y++)
            {
                for (int x = math.max(0, minX); x <= math.min(grid.Width - 1, maxX); x++)
                {
                    int i = grid.IndexOf(x, y);
                    if (!mask[i])
                    {
                        continue;
                    }
                    Vector3 c = grid.CellToWorldCenter(x, y);
                    float dx = c.x - centre.x;
                    float dz = c.z - centre.y;
                    if (dx * dx + dz * dz <= r2)
                    {
                        damage[i] += value;
                        any = true;
                    }
                }
            }
            if (!any && grid.TryWorldToCell(new Vector3(centre.x, 0f, centre.y), out int cx, out int cy))
            {
                // Radius smaller than a cell: the divot still marks its own cell.
                int i = grid.IndexOf(cx, cy);
                if (mask[i])
                {
                    damage[i] += value;
                }
            }
        }

        private static long BucketKey(int bx, int by) => ((long)bx << 32) ^ (uint)by;

        private static bool TooClose(Dictionary<long, List<Vector2>> buckets, Vector2 point, float spacing)
        {
            int bx = Mathf.FloorToInt(point.x / spacing);
            int by = Mathf.FloorToInt(point.y / spacing);
            float s2 = spacing * spacing;
            for (int dy = -1; dy <= 1; dy++)
            {
                for (int dx = -1; dx <= 1; dx++)
                {
                    if (!buckets.TryGetValue(BucketKey(bx + dx, by + dy), out List<Vector2> list))
                    {
                        continue;
                    }
                    for (int k = 0; k < list.Count; k++)
                    {
                        if ((list[k] - point).sqrMagnitude < s2)
                        {
                            return true;
                        }
                    }
                }
            }
            return false;
        }

        private static void AddToBucket(Dictionary<long, List<Vector2>> buckets, Vector2 point, float spacing)
        {
            long key = BucketKey(Mathf.FloorToInt(point.x / spacing), Mathf.FloorToInt(point.y / spacing));
            if (!buckets.TryGetValue(key, out List<Vector2> list))
            {
                list = new List<Vector2>(2);
                buckets.Add(key, list);
            }
            list.Add(point);
        }

        /// <summary>Deterministic per-cell hash in [0,1).</summary>
        private static float Hash01(uint index, uint seed)
        {
            uint h = math.hash(new uint2(index, seed));
            return (h & 0x00FFFFFFu) / 16777216f;
        }

        /// <summary>Match seed: stadium seed × day with a salt distinct from the night simulation's.</summary>
        public static uint MatchSeed(uint stadiumSeed, int day)
        {
            uint n = stadiumSeed * 2654435761u ^ ((uint)day * 2246822519u + 0x9E3779B9u);
            n ^= n >> 13;
            n *= 0x85EBCA6Bu;
            n ^= n >> 16;
            return n == 0 ? 1u : n;
        }
    }
}
