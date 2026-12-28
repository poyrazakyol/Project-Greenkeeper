using System.Collections.Generic;
using Greenkeeper.Pitch;
using Unity.Mathematics;
using UnityEngine;

namespace Greenkeeper.Gameplay
{
    /// <summary>Something that throws a shadow: a tree crown (ball) or a stand (upright box).</summary>
    public struct ShadeCaster
    {
        public Vector3 Centre;
        public Vector3 HalfSize;
        public bool IsBall;
    }

    /// <summary>
    /// Where the pitch dries slower and where rain collects (GDD §3.2.4,
    /// M.10d): shade over the day from the real trees and stands and the real
    /// sun path, and a few fixed low spots. Quantised to the classes of
    /// <see cref="DayMoisture"/>. Built once per stadium set; pure.
    /// </summary>
    public static class PitchClimateMap
    {
        /// <summary>Coarse sampling step in cells (1 m): shade has soft edges anyway.</summary>
        private const int Step = 2;
        private const int SunSamples = 12;

        public static byte[] BuildClasses(PitchGrid grid, IReadOnlyList<ShadeCaster> casters, LookProfileSO look, float[] lowSpots)
        {
            float[] shade = BuildShade(grid, casters, look);
            var classes = new byte[grid.CellCount];
            for (int i = 0; i < classes.Length; i++)
            {
                classes[i] = DayMoisture.ClassOf(DayMoisture.LevelOf(shade[i]), DayMoisture.LevelOf(lowSpots[i]));
            }
            return classes;
        }

        /// <summary>Share of the day each cell spends in shade, 0–1.</summary>
        public static float[] BuildShade(PitchGrid grid, IReadOnlyList<ShadeCaster> casters, LookProfileSO look)
        {
            var suns = new Vector3[SunSamples];
            for (int k = 0; k < SunSamples; k++)
            {
                LookKey key = look.Evaluate((k + 0.5f) / SunSamples);
                suns[k] = SunDirection(key.sunElevationDeg, key.sunAzimuthDeg);
            }
            var shade = new float[grid.CellCount];
            for (int y = 0; y < grid.Height; y += Step)
            {
                for (int x = 0; x < grid.Width; x += Step)
                {
                    Vector3 p = grid.CellToWorldCenter(x, y);
                    int shaded = 0;
                    for (int k = 0; k < SunSamples; k++)
                    {
                        if (IsShaded(p, suns[k], casters))
                        {
                            shaded++;
                        }
                    }
                    float value = shaded / (float)SunSamples;
                    for (int dy = 0; dy < Step && y + dy < grid.Height; dy++)
                    {
                        for (int dx = 0; dx < Step && x + dx < grid.Width; dx++)
                        {
                            shade[grid.IndexOf(x + dx, y + dy)] = value;
                        }
                    }
                }
            }
            return shade;
        }

        /// <summary>Toward the sun; azimuth 0 = +Z, 90 = +X (LookKey).</summary>
        public static Vector3 SunDirection(float elevationDeg, float azimuthDeg)
        {
            float e = elevationDeg * Mathf.Deg2Rad;
            float a = azimuthDeg * Mathf.Deg2Rad;
            return new Vector3(Mathf.Cos(e) * Mathf.Sin(a), Mathf.Sin(e), Mathf.Cos(e) * Mathf.Cos(a));
        }

        private static bool IsShaded(Vector3 p, Vector3 sun, IReadOnlyList<ShadeCaster> casters)
        {
            for (int i = 0; i < casters.Count; i++)
            {
                ShadeCaster c = casters[i];
                Vector3 to = c.Centre - p;
                if (c.IsBall)
                {
                    // Crown as an ellipsoid: scale it to a unit ball, then ray against ball.
                    var o = new Vector3(to.x / c.HalfSize.x, to.y / c.HalfSize.y, to.z / c.HalfSize.z);
                    var d = new Vector3(sun.x / c.HalfSize.x, sun.y / c.HalfSize.y, sun.z / c.HalfSize.z);
                    float along = Vector3.Dot(o, d);
                    if (along > 0f && o.sqrMagnitude - along * along / d.sqrMagnitude <= 1f)
                    {
                        return true;
                    }
                }
                else if (HitsBox(to, sun, c.HalfSize))
                {
                    return true;
                }
            }
            return false;
        }

        private static bool HitsBox(Vector3 toCentre, Vector3 dir, Vector3 half)
        {
            float near = 0f;
            float far = float.MaxValue;
            for (int a = 0; a < 3; a++)
            {
                if (Mathf.Abs(dir[a]) < 1e-6f)
                {
                    if (Mathf.Abs(toCentre[a]) > half[a])
                    {
                        return false;
                    }
                    continue;
                }
                float t0 = (toCentre[a] - half[a]) / dir[a];
                float t1 = (toCentre[a] + half[a]) / dir[a];
                near = Mathf.Max(near, Mathf.Min(t0, t1));
                far = Mathf.Min(far, Mathf.Max(t0, t1));
            }
            return near <= far;
        }

        /// <summary>Crowns and stands of a stadium set (sizes of SM_Tree_A and SM_Stand_Small).</summary>
        public static List<ShadeCaster> CastersOf(IReadOnlyList<StadiumProp> props, in StadiumPropSizes sizes)
        {
            var casters = new List<ShadeCaster>();
            foreach (StadiumProp prop in props)
            {
                if (prop.Kind == StadiumPropKind.Tree)
                {
                    float s = 0.5f * (prop.Scale.x + prop.Scale.z);
                    casters.Add(new ShadeCaster
                    {
                        Centre = prop.Position + Vector3.up * (sizes.treeCrownCentreM * prop.Scale.y),
                        HalfSize = new Vector3(sizes.treeCrownRadiusM * s, sizes.treeCrownHalfHeightM * prop.Scale.y, sizes.treeCrownRadiusM * s),
                        IsBall = true
                    });
                }
                else if (prop.Kind == StadiumPropKind.Stand)
                {
                    casters.Add(new ShadeCaster
                    {
                        Centre = prop.Position + Vector3.up * (sizes.standHeightM * 0.5f),
                        HalfSize = new Vector3(sizes.standWidthM, sizes.standHeightM, sizes.standDepthM) * 0.5f
                    });
                }
            }
            return casters;
        }

        /// <summary>Fixed low spots of the ground: 1 in the middle of a spot, 0 on level turf.</summary>
        public static float[] BuildLowSpots(PitchGrid grid, Vector2 pitchHalf, WeatherProfileSO weather, uint stadiumSeed)
        {
            var low = new float[grid.CellCount];
            var random = new Unity.Mathematics.Random(math.hash(new uint2(stadiumSeed, 0x51ED270Bu)) | 1u);
            var centres = new List<Vector2>();
            for (int attempt = 0; attempt < 400 && centres.Count < weather.lowSpotCount; attempt++)
            {
                var centre = new Vector2(random.NextFloat(-1f, 1f) * (pitchHalf.x - 6f), random.NextFloat(-1f, 1f) * (pitchHalf.y - 5f));
                float radius = random.NextFloat(weather.lowSpotRadiusMinM, weather.lowSpotRadiusMaxM);
                if (centres.Exists(c => (c - centre).sqrMagnitude < 14f * 14f))
                {
                    continue;
                }
                centres.Add(centre);
                for (int i = 0; i < low.Length; i++)
                {
                    Vector3 p = grid.CellToWorldCenter(i % grid.Width, i / grid.Width);
                    float dx = p.x - centre.x;
                    float dz = p.z - centre.y;
                    float d = math.sqrt(dx * dx + dz * dz) / radius;
                    if (d < 1.4f)
                    {
                        // Uneven rim, so a puddle is no disc.
                        d *= 1f + 0.25f * ValueNoise.Signed(p.x / 1.7f, p.z / 1.7f, stadiumSeed + 77u);
                        low[i] = math.max(low[i], math.saturate(1.15f - d * d));
                    }
                }
            }
            return low;
        }
    }
}
