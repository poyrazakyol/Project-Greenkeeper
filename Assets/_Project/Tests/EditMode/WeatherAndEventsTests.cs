using System.Collections.Generic;
using Greenkeeper.Core;
using Greenkeeper.EditorTools;
using Greenkeeper.Gameplay;
using Greenkeeper.Pitch;
using Greenkeeper.Tools;
using NUnit.Framework;
using Unity.Collections;
using UnityEditor;
using UnityEngine;

namespace Greenkeeper.Tests
{
    /// <summary>
    /// M.10d cores: the day plan draw (fairness over many careers), the
    /// moisture of a day, shade and low spots of the real stadium, the small
    /// events, the derby and the fuel tank.
    /// </summary>
    public class WeatherAndEventsTests
    {
        private WeatherProfileSO _weather;
        private DayEventProfileSO _events;
        private ContractSO _tier1;
        private StadiumDefinitionSO _stadium;

        [SetUp]
        public void SetUp()
        {
            _weather = ScriptableObject.CreateInstance<WeatherProfileSO>();
            _events = ScriptableObject.CreateInstance<DayEventProfileSO>();
            _tier1 = AssetDatabase.LoadAssetAtPath<ContractSO>(StadiumSceneBuilder.ContractTier1Path);
            _stadium = AssetDatabase.LoadAssetAtPath<StadiumDefinitionSO>(StadiumSceneBuilder.StadiumDefinitionPath);
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_weather);
            Object.DestroyImmediate(_events);
        }

        /// <summary>A career promoted after day 5, twenty days long.</summary>
        private List<DayPlan> Career(uint seed, int days = 20)
        {
            ContractInfo first = _tier1.ToInfo(1);
            ContractInfo second = _tier1.nextContract.ToInfo(6, true);
            var plans = new List<DayPlan>();
            for (int day = 1; day <= days; day++)
            {
                DayPlan previous = day > 1 ? plans[day - 2] : default;
                DayPlan before = day > 2 ? plans[day - 3] : default;
                plans.Add(DayPlanGenerator.Generate(seed, day, day <= 5 ? first : second, previous, before, _weather, _events));
            }
            return plans;
        }

        [Test]
        public void ThousandCareers_NeverTwoDifficultiesOnOneDay_NorThreeAlikeInARow()
        {
            ContractInfo second = _tier1.nextContract.ToInfo(6, true);
            var weatherDays = new int[4];
            var eventDays = new int[4];
            for (uint seed = 1; seed <= 1000; seed++)
            {
                List<DayPlan> plans = Career(seed);
                for (int k = 0; k < plans.Count; k++)
                {
                    DayPlan p = plans[k];
                    weatherDays[(int)p.Weather]++;
                    eventDays[(int)p.Event]++;
                    if (p.DifficultyCount > 1 || (p.Day <= 2 && p.DifficultyCount > 0))
                    {
                        Assert.Fail($"seed {seed}: {p}");
                    }
                    if (k >= 2 && p.SameDifficultyAs(plans[k - 1]) && plans[k - 1].SameDifficultyAs(plans[k - 2]))
                    {
                        Assert.Fail($"seed {seed}: three alike up to {p}");
                    }
                    if (p.Event == DayEventKind.Derby
                        && (p.Day < 6 || !MatchCalendar.IsMatchDay(p.Day, second) || MatchCalendar.MatchesPlayedThrough(p.Day, second) < 2))
                    {
                        Assert.Fail($"seed {seed}: derby on {p}");
                    }
                    if (p.Event == DayEventKind.YouthTraining && p.Day > 5 && MatchCalendar.IsMatchDay(p.Day, second))
                    {
                        Assert.Fail($"seed {seed}: training on a match day {p}");
                    }
                }
            }
            TestContext.WriteLine($"clear {weatherDays[0] / 200f} % cloudy {weatherDays[1] / 200f} % hot {weatherDays[2] / 200f} % rain {weatherDays[3] / 200f} %");
            TestContext.WriteLine($"derby {eventDays[1] / 200f} % training {eventDays[2] / 200f} % moles {eventDays[3] / 200f} %");
            foreach (int n in weatherDays) Assert.That(n, Is.GreaterThan(2000), "every weather is met");
            for (int k = 1; k < 4; k++) Assert.That(eventDays[k], Is.GreaterThan(600), "every event is met");
        }

        [Test]
        public void ThousandCareers_FirstDifficultyComesOnDayThreeOrFour()
        {
            var kinds = new int[3];
            int onDayThree = 0;
            for (uint seed = 1; seed <= 1000; seed++)
            {
                List<DayPlan> plans = Career(seed, 4);
                Assert.That(plans[2].DifficultyCount + plans[3].DifficultyCount, Is.GreaterThan(0), $"seed {seed}: {plans[2]}, {plans[3]}");
                bool third = plans[2].DifficultyCount > 0;
                onDayThree += third ? 1 : 0;
                DayPlan first = third ? plans[2] : plans[3];
                kinds[first.Weather == WeatherKind.Hot ? 0 : first.Weather == WeatherKind.Rain ? 1 : 2]++;
            }
            TestContext.WriteLine($"day 3 in {onDayThree / 10f} %; hot {kinds[0]}, rain {kinds[1]}, event {kinds[2]}");
            foreach (int n in kinds) Assert.That(n, Is.GreaterThan(150), "every kind can be the first");
        }

        [Test]
        public void Plan_IsDeterministic_AndCareersDiffer()
        {
            CollectionAssert.AreEqual(Career(42), Career(42));
            CollectionAssert.AreNotEqual(Career(42), Career(43));
        }

        // ------------------------------------------------------------ moisture of a day

        [TestCase(1)]
        [TestCase(7)]
        [TestCase(1920)]
        public void DayMoisture_AnyTickLength_GivesTheSameDay(int ticks)
        {
            var moisture = new DayMoisture();
            moisture.Configure(_weather.rain.ToMoisture());
            var delta = new int[DayMoisture.ClassCount];
            var sum = new int[DayMoisture.ClassCount];
            for (int k = 0; k < ticks; k++)
            {
                moisture.Fill(delta, k / (float)ticks, (k + 1) / (float)ticks);
                for (int c = 0; c < sum.Length; c++) sum[c] += delta[c];
            }
            Assert.That(sum[DayMoisture.ClassOf(0, 0)], Is.EqualTo(30));
            Assert.That(sum[DayMoisture.ClassOf(0, 7)], Is.EqualTo(70), "low spots collect more");
        }

        /// <summary>
        /// Ending the day early is no way around the weather: whoever stops
        /// after the watering and presses "Günü Bitir" gets the pitch of the
        /// one who watches the clock until the evening. The running day is the
        /// tick of PitchController (weather, then spread), the ending its
        /// FinishMoistureDay.
        /// </summary>
        [TestCase(WeatherKind.Clear)]
        [TestCase(WeatherKind.Cloudy)]
        [TestCase(WeatherKind.Hot)]
        [TestCase(WeatherKind.Rain)]
        public void EndingTheDayEarly_LeavesTheMoistureOfAFullDay(WeatherKind kind)
        {
            const float tick = 0.25f, daySeconds = 480f, rate = 0.12f;
            const int ticks = (int)(daySeconds / tick);
            var stadium = AssetDatabase.LoadAssetAtPath<StadiumDefinitionSO>(StadiumSceneBuilder.StadiumDefinitionPath);
            var weather = AssetDatabase.LoadAssetAtPath<WeatherProfileSO>(ProgressionAssetsBuilder.WeatherPath);
            var day = new DayMoisture();
            day.Configure(weather.Get(kind).ToMoisture());
            var delta = new int[DayMoisture.ClassCount];
            using (PitchGrid grid = PitchGrid.CreateCentered(stadium, Unity.Collections.Allocator.Persistent))
            {
                PitchGridInitializer.Initialize(grid, stadium.ToInitParams());
                int w = grid.Width, h = grid.Height;
                var classes = new byte[grid.CellCount];
                var full = new byte[grid.CellCount];
                var next = new byte[grid.CellCount];
                for (int i = 0; i < full.Length; i++)
                {
                    int x = i % w, y = i / w;
                    classes[i] = DayMoisture.ClassOf(x * 8 / w, (x / 9 + y / 9) % 11 == 0 ? 7 : 0);
                    full[i] = grid.Cells[i].Moisture;
                }
                // Stops right after the work, at noon, and between two ticks shortly before the evening.
                int[] stops = { ticks / 10, ticks / 2, ticks * 9 / 10 };
                var early = new List<byte[]>();
                float applied = 0f;
                for (int k = 1; k <= ticks; k++)
                {
                    if (k == ticks / 12)
                    {
                        // The day's work: one strip watered to the brim, one well.
                        for (int i = 0; i < full.Length; i++)
                        {
                            int y = i / w;
                            full[i] = (byte)Mathf.Min(100, full[i] + (y > 20 && y < 40 ? 80 : y > 80 && y < 100 ? 30 : 0));
                        }
                    }
                    float time01 = k * tick / daySeconds;
                    PitchMoistureSim.ApplyWeather(full, classes, delta, day, applied, time01);
                    applied = time01;
                    PitchMoistureSim.Diffuse(full, next, w, h, rate);
                    System.Array.Copy(next, full, full.Length);
                    int stop = System.Array.IndexOf(stops, k);
                    if (stop >= 0)
                    {
                        var cells = (byte[])full.Clone();
                        float since = stop * 0.1f; // seconds since the last tick
                        PitchMoistureSim.FinishDay(cells, new byte[cells.Length], classes, delta, day, w, h,
                            applied, applied + since / daySeconds, since, tick, daySeconds, rate);
                        early.Add(cells);
                    }
                }
                Assert.That(early.Count, Is.EqualTo(stops.Length));
                foreach (byte[] cells in early)
                {
                    int worst = 0, total = 0;
                    for (int i = 0; i < full.Length; i++)
                    {
                        int d = Mathf.Abs(cells[i] - full[i]);
                        worst = Mathf.Max(worst, d);
                        total += d;
                    }
                    // A tick may fall a rounding error before or after a whole unit; never more.
                    Assert.That(worst, Is.LessThanOrEqualTo(1), kind + " worst cell");
                    Assert.That(total / (float)full.Length, Is.LessThan(0.02f), kind + " on average");
                    // Ending twice changes nothing.
                    var again = (byte[])cells.Clone();
                    PitchMoistureSim.FinishDay(again, new byte[again.Length], classes, delta, day, w, h, 1f, 1f, 0f, tick, daySeconds, rate);
                    CollectionAssert.AreEqual(cells, again);
                }
            }
        }

        [Test]
        public void HotDay_SunDriesFarMoreThanShade()
        {
            var moisture = new DayMoisture();
            var delta = new int[DayMoisture.ClassCount];
            moisture.Configure(_weather.hot.ToMoisture());
            moisture.Fill(delta, 0f, 1f);
            Assert.That(delta[DayMoisture.ClassOf(0, 0)], Is.EqualTo(-25));
            Assert.That(delta[DayMoisture.ClassOf(7, 0)], Is.InRange(-14, -12));
            moisture.Configure(_weather.clear.ToMoisture());
            moisture.Fill(delta, 0f, 1f);
            Assert.That(delta[DayMoisture.ClassOf(0, 0)], Is.EqualTo(-14));
        }

        // ------------------------------------------------------------ stadium maps

        [Test]
        public void StadiumMaps_TreesShadeTheEdges_LowSpotsAreFewAndSmall()
        {
            var env = AssetDatabase.LoadAssetAtPath<StadiumEnvironmentSO>("Assets/_Project/Data/StadiumEnvironment_Default.asset");
            var look = AssetDatabase.LoadAssetAtPath<LookProfileSO>("Assets/_Project/Data/Look_Stadium.asset");
            var half = new Vector2(_stadium.pitchLengthM, _stadium.pitchWidthM) * 0.5f;
            PitchGrid grid = PitchGrid.CreateCentered(_stadium, Allocator.Persistent);
            try
            {
                bool[] mask = PitchInspection.BuildPitchMask(grid, _stadium.pitchLengthM, _stadium.pitchWidthM);
                foreach (int tier in new[] { 1, 2 })
                {
                    List<StadiumProp> props = StadiumLayout.Tier(half, _stadium.boundaryMarginM, tier == 1 ? env.tier1 : env.tier2, env.sizes, (uint)env.seed);
                    List<ShadeCaster> casters = PitchClimateMap.CastersOf(props, env.sizes);
                    var watch = System.Diagnostics.Stopwatch.StartNew();
                    float[] shade = PitchClimateMap.BuildShade(grid, casters, look);
                    double ms = watch.Elapsed.TotalMilliseconds;
                    float centre = shade[grid.IndexOf(grid.Width / 2, grid.Height / 2)];
                    int cells = 0, shaded = 0;
                    float max = 0f;
                    for (int i = 0; i < shade.Length; i++)
                    {
                        if (!mask[i]) continue;
                        cells++;
                        if (shade[i] >= 0.15f) shaded++;
                        max = Mathf.Max(max, shade[i]);
                    }
                    TestContext.WriteLine($"tier {tier}: {casters.Count} casters, {100f * shaded / cells:0.0} % of the pitch shaded ≥ 15 % of the day, most {max:0.00}, {ms:0} ms");
                    Assert.That(centre, Is.LessThan(0.35f), "the middle is open");
                    Assert.That(max, Is.GreaterThan(0.1f), "some turf gets shade");
                }

                float[] low = PitchClimateMap.BuildLowSpots(grid, half, _weather, (uint)_stadium.initialStateSeed);
                int wet = 0, all = 0;
                for (int i = 0; i < low.Length; i++)
                {
                    if (!mask[i]) continue;
                    all++;
                    if (low[i] > 0.3f) wet++;
                }
                TestContext.WriteLine($"low spots {100f * wet / all:0.0} % of the pitch");
                Assert.That(wet / (float)all, Is.InRange(0.01f, 0.06f));
            }
            finally
            {
                grid.Dispose();
            }
        }

        // ------------------------------------------------------------ events

        [Test]
        public void MoleHeaps_FiveToEight_Apart_OffTheLines_AndTheForkFixesThem()
        {
            var half = new Vector2(52.5f, 34f);
            for (uint seed = 1; seed <= 300; seed++)
            {
                List<Vector2> heaps = DayEvents.MoleHeaps(seed, half, _events);
                Assert.That(heaps.Count, Is.InRange(5, 8));
                for (int a = 0; a < heaps.Count; a++)
                {
                    Assert.That(Mathf.Abs(heaps[a].x), Is.LessThanOrEqualTo(half.x - _events.heapEdgeM));
                    Assert.That(Mathf.Abs(heaps[a].y), Is.LessThanOrEqualTo(half.y - _events.heapEdgeM));
                    for (int b = a + 1; b < heaps.Count; b++)
                    {
                        Assert.That(Vector2.Distance(heaps[a], heaps[b]), Is.GreaterThanOrEqualTo(_events.heapSpacingM));
                    }
                }
            }

            PitchGrid grid = PitchGrid.CreateCentered(_stadium, Allocator.Persistent);
            try
            {
                var heap = new Vector2(4.25f, 3.25f);
                DayEvents.RaiseHeaps(grid, new[] { heap }, _events);
                grid.TryWorldToCell(new Vector3(heap.x, 0f, heap.y), out int x, out int y);
                Assert.That(grid.Cells[grid.IndexOf(x, y)].Damage, Is.EqualTo(_events.heapDamage));
                var fork = new RepairTool(AssetDatabase.LoadAssetAtPath<RepairToolDefinitionSO>(StadiumSceneBuilder.RepairDefinitionPath));
                var eye = new Vector3(heap.x, 1.6f, heap.y);
                for (int k = 0; k < 60; k++)
                {
                    fork.OnUseHeld(new ToolContext(eye, Vector3.forward, new Ray(eye, Vector3.down), grid, _ => { }), 1f / 60f);
                }
                foreach (CellState c in grid.Cells)
                {
                    Assert.That((int)c.Damage, Is.EqualTo(0), "one second of forking levels a heap");
                }
            }
            finally
            {
                grid.Dispose();
            }
        }

        [Test]
        public void Heap_SinksWithTheDamage_AndIsGoneWhenRepaired()
        {
            using (PitchGrid grid = PitchGrid.CreateCentered(_stadium, Allocator.Persistent))
            {
                var heap = new Vector2(10.2f, -4.1f);
                var buffer = new List<Vector2Int>();
                DayEvents.RaiseHeaps(grid, new[] { heap }, _events);
                Assert.That(DayEvents.HeapLeft01(grid, heap, _events, buffer), Is.EqualTo(1f));
                Assert.That(DayEvents.HeapLeft01(grid, new Vector2(-10f, 4f), _events, buffer), Is.Zero);
                foreach (int damage in new[] { 40, _events.heapGoneBelowDamage - 1 })
                {
                    var cells = grid.Cells;
                    for (int i = 0; i < cells.Length; i++)
                    {
                        CellState c = cells[i];
                        c.Damage = (byte)Mathf.Min(c.Damage, damage);
                        cells[i] = c;
                    }
                    float left = DayEvents.HeapLeft01(grid, heap, _events, buffer);
                    Assert.That(left, damage == 40 ? Is.InRange(0.4f, 0.7f) : Is.EqualTo(0f));
                }
                DayEvents.RaiseHeaps(grid, new[] { heap }, _events);
                DayEvents.LevelHeaps(grid, new[] { heap }, _events);
                Assert.That(DayEvents.HeapLeft01(grid, heap, _events, buffer), Is.Zero);
            }
        }

        [Test]
        public void YouthTraining_WearsOnlyItsZone_AndLessThanAMatch()
        {
            var profile = AssetDatabase.LoadAssetAtPath<MatchDamageProfileSO>(StadiumSceneBuilder.MatchDamageProfilePath);
            var half = new Vector2(52.5f, 34f);
            PitchGrid grid = PitchGrid.CreateCentered(_stadium, Allocator.Persistent);
            try
            {
                PitchGridInitializer.Initialize(grid, _stadium.ToInitParams());
                bool[] mask = PitchInspection.BuildPitchMask(grid, 105f, 68f);
                var places = new HashSet<int>();
                for (uint s = 0; s < 60; s++)
                {
                    Rect z = DayEvents.TrainingZone(s, half, _events, out int place);
                    places.Add(place);
                    Assert.That(z.xMin >= -half.x - 1e-3f && z.xMax <= half.x + 1e-3f && z.yMin >= -half.y - 1e-3f && z.yMax <= half.y + 1e-3f, Is.True);
                }
                Assert.That(places.Count, Is.EqualTo(6));

                Rect zone = DayEvents.TrainingZone(5u, half, _events, out _);
                MatchDamageReport report = DayEvents.Train(grid, mask, zone, profile.ToParams(_stadium), _events, 9u);
                Assert.That(report.DamagedCellCount, Is.GreaterThan(0));
                for (int i = 0; i < grid.CellCount; i++)
                {
                    Vector3 c = grid.CellToWorldCenter(i % grid.Width, i / grid.Width);
                    if (grid.Cells[i].Damage > 0 && !zone.Contains(new Vector2(c.x, c.z)))
                    {
                        Assert.Fail($"damage outside the zone at {c}");
                    }
                }
                MatchDamageReport match = MatchDamageGenerator.Apply(grid, mask, profile.ToParams(_stadium), 9u);
                Assert.That(report.DivotCount, Is.LessThan(match.DivotCount * 0.6f));
            }
            finally
            {
                grid.Dispose();
            }
        }

        [Test]
        public void Derby_RaisesEveryGrade_AndPaysMore()
        {
            var derby = new DayPlan { Day = 10, Event = DayEventKind.Derby };
            InspectionStandard league = InspectionTestUtil.UnitStandard();
            InspectionStandard hard = DayEvents.StandardFor(league, derby, _events);
            Assert.That(PitchInspection.GradeFor(89f, league), Is.EqualTo(InspectionGrade.A));
            Assert.That(PitchInspection.GradeFor(89f, hard), Is.EqualTo(InspectionGrade.B));
            Assert.That(PitchInspection.GradeFor(100f, hard), Is.EqualTo(InspectionGrade.APlus), "the top grade stays in reach");
            Assert.That(DayEvents.PayMultiplier(derby, _events), Is.EqualTo(1.6f));
            Assert.That(DayEvents.PayMultiplier(default, _events), Is.EqualTo(1f));
        }

        // ------------------------------------------------------------ fuel

        [Test]
        public void Fuel_BurnsWithCutting_StopsAtEmpty_RefillsAndScales()
        {
            var tank = new FuelTank(200f);
            Assert.That(tank.Fill01, Is.EqualTo(1f), "full in the morning");
            tank.Burn(50f);
            Assert.That(tank.Seconds, Is.EqualTo(150f));
            tank.SetCapacity(400f);
            Assert.That(tank.Fill01, Is.EqualTo(0.75f), "a new mower keeps the share");
            tank.Burn(1000f);
            Assert.That(tank.IsEmpty, Is.True);
            Assert.That(tank.Seconds, Is.EqualTo(0f));
            tank.Refill();
            Assert.That(tank.Seconds, Is.EqualTo(400f));
            tank.Restore(9999f);
            Assert.That(tank.Seconds, Is.EqualTo(400f));

            var none = new FuelTank(0f);
            none.Burn(100f);
            Assert.That(none.IsEmpty, Is.False, "no fuel data: never runs dry");
        }
    }
}
