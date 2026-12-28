using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using Greenkeeper.Core;
using Greenkeeper.EditorTools;
using Greenkeeper.Gameplay;
using Greenkeeper.Pitch;
using Greenkeeper.Tools;
using Unity.Collections;
using Unity.Mathematics;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;
using Random = Unity.Mathematics.Random;

namespace Greenkeeper.Tests
{
    /// <summary>
    /// Every tunable asset of a season as an in-memory copy, so a probe can try
    /// values ("League1.areaKneeShare=0.3") without touching the files. Built
    /// and changed on the main thread; the seasons only read it.
    /// </summary>
    internal sealed class BalanceAssets : IDisposable
    {
        public const string StadiumPath = "Assets/_Project/Data/Stadium_Default.asset";
        public const string LineLayoutPath = "Assets/_Project/Data/LineLayout_Default.asset";
        public const string EnvironmentPath = "Assets/_Project/Data/StadiumEnvironment_Default.asset";
        public const string LookPath = "Assets/_Project/Data/Look_Stadium.asset";

        // Names used by Set().
        public StadiumDefinitionSO Stadium;
        public GrassGrowthProfileSO Growth;
        public MatchDamageProfileSO Damage;
        public ContractSO Contract1, Contract2;
        public LeagueStandardSO League1, League2;
        public WeatherProfileSO Weather;
        public DayEventProfileSO Events;
        public ToolDefinitionSO Mower, WideMower, StadiumMower;
        public LinerToolDefinitionSO Liner, LinerPro, LaserLiner;
        public HoseToolDefinitionSO Hose, HosePro, RainGun;
        public RepairToolDefinitionSO Fork, WideFork;
        public SprinklerDefinitionSO SprinklerPair, SprinklerFour;
        public FuelTanksSO Fuel;

        public ShopCatalogSO Catalog;
        public IdealLine[] Ideal;
        public LineScoreParams LineParams;
        public List<Vector2[]> Tour;
        public float LineLengthM, LineTransitM;
        /// <summary>Moisture class of every cell: [0] K1 set, [1] K2 set.</summary>
        public byte[][] Classes;
        public bool[] Mask;
        /// <summary>Pitch cells row by row along the length.</summary>
        public int[][] Rows;
        public int PitchCells;
        /// <summary>Cells a sprinkler reaches from each of its 6 × 4 places.</summary>
        public int[][] SprinklerSpots;

        private readonly List<Object> _owned = new List<Object>();

        public static BalanceAssets Load(IEnumerable<string> overrides = null)
        {
            var a = new BalanceAssets
            {
                Ideal = Asset<LineLayoutSO>(LineLayoutPath).BuildIdeal(),
                LineParams = Asset<LineLayoutSO>(LineLayoutPath).ToScoreParams()
            };
            a.Stadium = a.Copy<StadiumDefinitionSO>(StadiumPath);
            a.Growth = a.Copy<GrassGrowthProfileSO>(StadiumSceneBuilder.GrowthProfileAssetPath);
            a.Damage = a.Copy<MatchDamageProfileSO>(StadiumSceneBuilder.MatchDamageProfilePath);
            a.Contract1 = a.Copy<ContractSO>(StadiumSceneBuilder.ContractTier1Path);
            a.Contract2 = a.Copy<ContractSO>(StadiumSceneBuilder.ContractTier2Path);
            a.League1 = a.Contract1.league = a.Own(Object.Instantiate(a.Contract1.league));
            a.League2 = a.Contract2.league = a.Own(Object.Instantiate(a.Contract2.league));
            a.Contract1.nextContract = a.Contract2;
            a.Weather = a.Copy<WeatherProfileSO>(ProgressionAssetsBuilder.WeatherPath);
            a.Events = a.Copy<DayEventProfileSO>(ProgressionAssetsBuilder.EventsPath);
            a.Mower = a.Copy<ToolDefinitionSO>(StadiumSceneBuilder.MowerDefinitionAssetPath);
            a.Liner = a.Copy<LinerToolDefinitionSO>(StadiumSceneBuilder.LinerDefinitionAssetPath);
            a.Hose = a.Copy<HoseToolDefinitionSO>(StadiumSceneBuilder.HoseDefinitionAssetPath);
            a.Fork = a.Copy<RepairToolDefinitionSO>(StadiumSceneBuilder.RepairDefinitionPath);

            // The shop's own upgrades, copied, in the shop's order.
            a.Catalog = a.Copy<ShopCatalogSO>(StadiumSceneBuilder.ShopCatalogPath);
            foreach (ShopCatalogSO.Offer offer in a.Catalog.offers)
            {
                offer.upgrade = a.Own(Object.Instantiate(offer.upgrade));
            }
            a.WideMower = (ToolDefinitionSO)a.Catalog.Get(0).upgrade;
            a.LinerPro = (LinerToolDefinitionSO)a.Catalog.Get(1).upgrade;
            a.HosePro = (HoseToolDefinitionSO)a.Catalog.Get(2).upgrade;
            a.WideFork = (RepairToolDefinitionSO)a.Catalog.Get(3).upgrade;
            a.SprinklerPair = (SprinklerDefinitionSO)a.Catalog.Get(4).upgrade;
            a.StadiumMower = (ToolDefinitionSO)a.Catalog.Get(5).upgrade;
            a.LaserLiner = (LinerToolDefinitionSO)a.Catalog.Get(6).upgrade;
            a.RainGun = (HoseToolDefinitionSO)a.Catalog.Get(7).upgrade;
            a.SprinklerFour = (SprinklerDefinitionSO)a.Catalog.Get(8).upgrade;
            var shop = Asset<ShopCatalogSO>(StadiumSceneBuilder.ShopCatalogPath);
            var fuel = Asset<FuelTanksSO>(ProgressionAssetsBuilder.FuelPath);
            a.Fuel = a.Copy<FuelTanksSO>(ProgressionAssetsBuilder.FuelPath);
            a.Fuel.tanks = new[]
            {
                new FuelTanksSO.Tank { mower = a.Mower, seconds = fuel.SecondsFor(Asset<ToolDefinitionSO>(StadiumSceneBuilder.MowerDefinitionAssetPath)) },
                new FuelTanksSO.Tank { mower = a.WideMower, seconds = fuel.SecondsFor((ToolDefinitionSO)shop.Get(0).upgrade) },
                new FuelTanksSO.Tank { mower = a.StadiumMower, seconds = fuel.SecondsFor((ToolDefinitionSO)shop.Get(5).upgrade) }
            };

            if (overrides != null)
            {
                foreach (string o in overrides)
                {
                    a.Set(o);
                }
            }
            a.BuildTour();
            a.BuildClasses();
            return a;
        }

        /// <summary>"Asset.field=value" or "Asset.struct.field=value"; "Asset.list[2]=value" for arrays.</summary>
        public void Set(string assignment)
        {
            string[] sides = assignment.Split('=');
            string[] path = sides[0].Trim().Split('.');
            FieldInfo root = typeof(BalanceAssets).GetField(path[0]) ?? throw new ArgumentException("no asset " + path[0]);
            SetField(root.GetValue(this), path, 1, sides[1].Trim());
        }

        private static object SetField(object target, string[] path, int k, string value)
        {
            string name = path[k];
            int bracket = name.IndexOf('[');
            FieldInfo f = target.GetType().GetField(bracket < 0 ? name : name.Substring(0, bracket))
                ?? throw new ArgumentException($"no field {name} in {target.GetType().Name}");
            if (bracket >= 0)
            {
                var array = (Array)f.GetValue(target);
                int index = int.Parse(name.Substring(bracket + 1).TrimEnd(']'));
                array.SetValue(Convert.ChangeType(value, array.GetType().GetElementType(), CultureInfo.InvariantCulture), index);
            }
            else if (k + 1 < path.Length)
            {
                f.SetValue(target, SetField(f.GetValue(target), path, k + 1, value));
            }
            else
            {
                f.SetValue(target, Convert.ChangeType(value, f.FieldType, CultureInfo.InvariantCulture));
            }
            return target;
        }

        /// <summary>Painting order a player would pick: nearest line end next, either direction.</summary>
        private void BuildTour()
        {
            var left = new List<Vector2[]>();
            foreach (IdealLine line in Ideal)
            {
                left.Add(line.Polyline);
            }
            Tour = new List<Vector2[]>(left.Count);
            Vector2 at = left[0][0];
            while (left.Count > 0)
            {
                int best = 0;
                bool reverse = false;
                float bestD = float.MaxValue;
                for (int k = 0; k < left.Count; k++)
                {
                    Vector2[] p = left[k];
                    float d0 = (p[0] - at).sqrMagnitude;
                    float d1 = (p[p.Length - 1] - at).sqrMagnitude;
                    if (d0 < bestD) { bestD = d0; best = k; reverse = false; }
                    if (d1 < bestD) { bestD = d1; best = k; reverse = true; }
                }
                var chosen = (Vector2[])left[best].Clone();
                left.RemoveAt(best);
                if (reverse)
                {
                    Array.Reverse(chosen);
                }
                if (Tour.Count > 0)
                {
                    LineTransitM += Vector2.Distance(at, chosen[0]);
                }
                Tour.Add(chosen);
                LineLengthM += Length(chosen);
                at = chosen[chosen.Length - 1];
            }
        }

        public static float Length(Vector2[] p)
        {
            float length = 0f;
            for (int k = 0; k < p.Length - 1; k++)
            {
                length += Vector2.Distance(p[k], p[k + 1]);
            }
            return length;
        }

        private void BuildClasses()
        {
            var env = Asset<StadiumEnvironmentSO>(EnvironmentPath);
            var look = Asset<LookProfileSO>(LookPath);
            var half = new Vector2(Stadium.pitchLengthM, Stadium.pitchWidthM) * 0.5f;
            Classes = new byte[2][];
            using (PitchGrid grid = PitchGrid.CreateCentered(Stadium, Allocator.Persistent))
            {
                BuildMaps(grid, half);
                float[] low = PitchClimateMap.BuildLowSpots(grid, half, Weather, (uint)Stadium.initialStateSeed);
                for (int t = 0; t < 2; t++)
                {
                    List<StadiumProp> props = StadiumLayout.Tier(half, Stadium.boundaryMarginM, t == 0 ? env.tier1 : env.tier2,
                        env.sizes, (uint)env.seed);
                    Classes[t] = PitchClimateMap.BuildClasses(grid, PitchClimateMap.CastersOf(props, env.sizes), look, low);
                }
            }
        }

        private void BuildMaps(PitchGrid grid, Vector2 half)
        {
            Mask = PitchInspection.BuildPitchMask(grid, Stadium.pitchLengthM, Stadium.pitchWidthM);
            var rows = new List<int[]>();
            for (int y = 0; y < grid.Height; y++)
            {
                var row = new List<int>();
                for (int x = 0; x < grid.Width; x++)
                {
                    if (Mask[grid.IndexOf(x, y)])
                    {
                        row.Add(grid.IndexOf(x, y));
                    }
                }
                if (row.Count > 0)
                {
                    rows.Add(row.ToArray());
                    PitchCells += row.Count;
                }
            }
            Rows = rows.ToArray();
            SprinklerSpots = new int[24][];
            var cells = new List<Vector2Int>();
            for (int k = 0; k < SprinklerSpots.Length; k++)
            {
                var c = new Vector3((k % 6 + 0.5f) / 6f * 2f * half.x - half.x, 0f, (k / 6 + 0.5f) / 4f * 2f * half.y - half.y);
                CapsuleCells.Collect(grid, c, c, SprinklerPair.radiusM, cells);
                SprinklerSpots[k] = cells.ConvertAll(v => grid.IndexOf(v.x, v.y)).ToArray();
            }
        }

        private T Copy<T>(string path) where T : Object => Own(Object.Instantiate(Asset<T>(path)));

        private T Own<T>(T o) where T : Object
        {
            _owned.Add(o);
            return o;
        }

        private static T Asset<T>(string path) where T : Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            return asset != null ? asset : throw new InvalidOperationException($"Balance asset missing: {path} (run the scene builder).");
        }

        public void Dispose()
        {
            foreach (Object o in _owned)
            {
                if (o != null)
                {
                    Object.DestroyImmediate(o);
                }
            }
            _owned.Clear();
        }
    }

    /// <summary>How somebody plays. The three profiles of Docs/BALANCE.md.</summary>
    internal sealed class PlayerProfile
    {
        public string Name;
        /// <summary>Share of the 480 s day spent working (the rest is looking around, menus, detours).</summary>
        public float Use;
        /// <summary>Part of the swath that is new turf: overlap, missed strips, crooked rows.</summary>
        public float MowEfficiency;
        /// <summary>Chance per pass that the safe cut height on the HUD is respected.</summary>
        public float FollowsSafeCut;
        /// <summary>Mean distance from the ideal line with the first liner (cm).</summary>
        public float LineWobbleCm;
        /// <summary>Plans which strip pays most at the next match; otherwise simply the longest grass first.</summary>
        public bool Plans;
        /// <summary>Largest part of a day given to the fork / of the rest of a match day to water.</summary>
        public float RepairShare;
        public float WaterShare;
        /// <summary>Chance to drain the puddles after rain on a match day.</summary>
        public float Drains;
        /// <summary>Waits with other purchases when they would delay the next mower.</summary>
        public bool SavesForMower;
        public int[] ShoppingOrder;

        public static PlayerProfile Novice() => new PlayerProfile
        {
            Name = "Acemi", Use = 0.45f, MowEfficiency = 0.8f, FollowsSafeCut = 0.5f, LineWobbleCm = 6f, Plans = false,
            RepairShare = 0.3f, WaterShare = 0.15f, Drains = 0.4f, SavesForMower = false,
            ShoppingOrder = new[] { 3, 2, 0, 1, 4, 5, 7, 8, 6 }
        };

        public static PlayerProfile Average() => new PlayerProfile
        {
            Name = "Ortalama", Use = 0.65f, MowEfficiency = 0.88f, FollowsSafeCut = 0.85f, LineWobbleCm = 3.5f, Plans = true,
            RepairShare = 0.4f, WaterShare = 0.35f, Drains = 0.8f, SavesForMower = false,
            ShoppingOrder = new[] { 0, 4, 3, 2, 1, 5, 8, 7, 6 }
        };

        public static PlayerProfile Good() => new PlayerProfile
        {
            Name = "İyi", Use = 0.85f, MowEfficiency = 0.95f, FollowsSafeCut = 1f, LineWobbleCm = 2f, Plans = true,
            RepairShare = 0.5f, WaterShare = 0.45f, Drains = 1f, SavesForMower = true,
            ShoppingOrder = new[] { 0, 5, 4, 3, 2, 1, 8, 7, 6 }
        };

        public static PlayerProfile[] All() => new[] { Novice(), Average(), Good() };
    }

    internal struct BalanceDayLog
    {
        public DayPlan Plan;
        public int Day;
        public int Tier;
        public int Owned;
        public float Budget;
        public float RepairSeconds;
        public float LineSeconds;
        public float WaterSeconds;
        public float DrainSeconds;
        public float MowSeconds;
        public float BasketSeconds;
        public float FuelSeconds;
        public int BasketFills;
        public int Refuels;
        public float MowedShare;
        public bool IsMatch;
        public InspectionScores Scores;
        public int Income;
        /// <summary>Money after the day.</summary>
        public int Balance;
        public string Bought;
        public bool Promoted;
        /// <summary>The shop still had something to work toward this morning.</summary>
        public bool HasGoal;

        public float Used => RepairSeconds + LineSeconds + WaterSeconds + DrainSeconds + MowSeconds + BasketSeconds + FuelSeconds;
    }

    internal sealed class SeasonRun
    {
        public uint Seed;
        public readonly List<BalanceDayLog> Days = new List<BalanceDayLog>();
        public int PromotionDay = -1;
        public bool Finished;
        /// <summary>Day each offer was bought, 0 = never.</summary>
        public readonly int[] BoughtOn = new int[ProgressionAssetsBuilder.OfferCount];

        public int LastDay => Days[Days.Count - 1].Day;

        public int Offers
        {
            get
            {
                int n = 0;
                foreach (int d in BoughtOn) if (d > 0) n++;
                return n;
            }
        }

        /// <summary>Days the stadium mower was in use before the season ended.</summary>
        public int StadiumMowerDays => BoughtOn[5] > 0 ? LastDay - BoughtOn[5] + 1 : 0;
    }

    /// <summary>
    /// Balance harness (M.8.5a, rebuilt in M.10d): plays a whole season on the
    /// real grid with the real data and the real pure cores (day plan, day
    /// moisture, cut rule, liner, fork, match damage, night, inspection, shop
    /// rules). Only the player is modelled (<see cref="PlayerProfile"/>).
    ///
    /// Documented approximations:
    /// - Work moves at walk × the tool's multiplier, transits at sprint; mowing
    ///   goes in rows along the pitch with a turn at each end, and a swath
    ///   counts with its width (the game cuts every cell it touches, so real
    ///   mowing is a little faster).
    /// - Water: a moving disc of radius r gives dose d to π r² · flow · mpl / d
    ///   m² per second. Sprinklers stand on a fixed set of spots.
    /// - The weather runs with the player's hours; water is dosed for the
    ///   evening. The player ends the day when the work is done, and the hours
    ///   that are left go through the game's own rule (PitchMoistureSim.
    ///   FinishDay). Moisture diffusion is left out (it moves water, it does
    ///   not add any).
    /// </summary>
    internal sealed class SeasonSim : IDisposable
    {
        public const float DayLengthSeconds = 480f;
        public const float WalkSpeed = 3.5f;   // FirstPersonController._walkSpeed default
        public const float SprintSpeed = 6f;   // FirstPersonController._sprintSpeed default
        public const float TurnSeconds = 1f;
        public const float RepairDt = 1f / 30f;
        public const float WaterMargin = 3f;   // aim this far inside the league's moisture minimum
        public const float RefuelWalkM = 60f;  // to the shed and back, on average
        public const float SprinklerWalkM = 25f;
        public const int MaxDays = 30;

        private readonly BalanceAssets _a;
        private readonly PlayerProfile _p;
        private readonly bool _weatherOn;
        private readonly PitchGrid _grid;
        private readonly bool[] _mask;
        private readonly int[][] _rows;
        private readonly List<Vector2> _covered = new List<Vector2>();
        private readonly float _cellArea;
        private readonly CellState[] _c;
        private readonly LinerTool _liner;
        private readonly RepairTool _fork;
        private readonly DayMoisture _moisture = new DayMoisture();
        /// <summary>Change per class from <see cref="_weatherAt"/> to the evening.</summary>
        private readonly int[] _delta = new int[DayMoisture.ClassCount];
        private readonly int[] _step = new int[DayMoisture.ClassCount];
        private readonly byte[] _bytes;
        private readonly byte[] _scratch;
        private float _weatherAt;
        private readonly EconomyLedger _ledger = new EconomyLedger();
        private readonly FuelTank _tank;
        private readonly uint _seed;
        private Random _random;
        private float _basket;
        private ContractSO _contract;
        private ContractInfo _info;
        private DayPlan _previous, _beforeThat;

        // Current tools.
        private ToolDefinitionSO _mower;
        private LinerToolDefinitionSO _linerDef;
        private HoseToolDefinitionSO _hose;
        private RepairToolDefinitionSO _forkDef;
        private SprinklerDefinitionSO _sprinkler;

        /// <summary>Never waters (balance criterion of the moisture item).</summary>
        public bool NeverWaters;

        public SeasonSim(BalanceAssets assets, PlayerProfile profile, uint seed, bool weatherOn = true)
        {
            _a = assets;
            _p = profile;
            _seed = seed;
            _weatherOn = weatherOn;
            _random = new Random(math.hash(new uint2(seed, 0x1B56C4E9u)) | 1u);
            _grid = PitchGrid.CreateCentered(assets.Stadium, Allocator.Persistent);
            PitchGridInitializer.Initialize(_grid, assets.Stadium.ToInitParams());
            _mask = assets.Mask;
            _cellArea = assets.Stadium.cellSizeM * assets.Stadium.cellSizeM;
            _c = new CellState[_grid.CellCount];
            _bytes = new byte[_grid.CellCount];
            _scratch = new byte[_grid.CellCount];
            _rows = assets.Rows;
            _mower = assets.Mower;
            _linerDef = assets.Liner;
            _hose = assets.Hose;
            _forkDef = assets.Fork;
            _liner = new LinerTool(_linerDef);
            _fork = new RepairTool(_forkDef);
            _tank = new FuelTank(_a.Fuel.SecondsFor(_mower));
            _contract = assets.Contract1;
            _info = _contract.ToInfo(1);
        }

        public void Dispose() => _grid.Dispose();

        /// <summary>First day to the final contract's season end (or MaxDays).</summary>
        public SeasonRun Play()
        {
            var run = new SeasonRun { Seed = _seed };
            int finalMatches = 0;
            for (int day = 1; day <= MaxDays; day++)
            {
                BalanceDayLog log = RunDay(day, run);
                run.Days.Add(log);
                if (log.IsMatch && _contract.seasonEndMatches > 0 && ++finalMatches >= _contract.seasonEndMatches)
                {
                    run.Finished = true;
                    break;
                }
                if (log.Promoted)
                {
                    run.PromotionDay = day;
                    _contract = _contract.nextContract;
                    _info = _contract.ToInfo(day + 1, true);
                    _ledger.ResetStreak();
                }
            }
            return run;
        }

        // ---------------------------------------------------------------- day

        private void Pull() => _grid.Cells.CopyTo(_c);
        private void Push() => _grid.Cells.CopyFrom(_c);

        private BalanceDayLog RunDay(int day, SeasonRun run)
        {
            DayPlan plan = _weatherOn
                ? DayPlanGenerator.Generate(_seed, day, _info, _previous, _beforeThat, _a.Weather, _a.Events)
                : CalmDay(day);
            _beforeThat = _previous;
            _previous = plan;
            WeatherSettings weather = _a.Weather.Get(plan.Weather);
            InspectionStandard standard = DayEvents.StandardFor(_contract.league.ToStandard(), plan, _a.Events);
            var log = new BalanceDayLog { Plan = plan, Day = day, Tier = _contract.Tier, HasGoal = HasGoal() };
            log.Bought = Shop(day, run);
            log.Owned = run.Offers;
            log.Budget = _p.Use * DayLengthSeconds * _random.NextFloat(0.92f, 1.08f);
            int untilMatch = MatchCalendar.DaysUntilNextMatch(day, _info);
            log.IsMatch = untilMatch == 0;

            if (plan.Event == DayEventKind.Moles)
            {
                DayEvents.RaiseHeaps(_grid, DayEvents.MoleHeaps(plan.Seed, PitchHalf, _a.Events), _a.Events);
            }
            _moisture.Configure(weather.ToMoisture());
            _weatherAt = 0f;
            _moisture.Fill(_delta, 0f, 1f);
            Pull();

            float left = log.Budget;
            if (!log.IsMatch && untilMatch == 1 && _p.Plans)
            {
                // The eve of a match: lines first, so match day is free for the rest.
                log.LineSeconds = Lines(standard, 1, left * 0.6f);
                left -= log.LineSeconds;
            }
            log.RepairSeconds = Repair(standard.DamageCellThreshold, left * _p.RepairShare);
            left -= log.RepairSeconds;
            if (log.IsMatch)
            {
                log.LineSeconds = Lines(standard, 0, left);
                left -= log.LineSeconds;
                bool drains = weather.rainPerDay > 0f && _random.NextFloat() < _p.Drains;
                if (drains)
                {
                    left -= DrainCost(); // the time is kept free for the end of the rain
                }
                if (!NeverWaters)
                {
                    PassTime((log.Budget - left) / DayLengthSeconds);
                    log.WaterSeconds = Water(standard, Mathf.Max(0f, left) * _p.WaterShare);
                    left -= log.WaterSeconds;
                }
                Mow(standard, untilMatch, left, weather.clippingsMultiplier, ref log);
                if (drains)
                {
                    PassTime(Mathf.Max(log.Budget / DayLengthSeconds, weather.rainEnd01));
                    log.DrainSeconds = Drain();
                }
                FinishDay();
            }
            else
            {
                Mow(standard, untilMatch, left, weather.clippingsMultiplier, ref log);
                FinishDay();
            }
            Push();

            if (log.IsMatch)
            {
                log.Scores = PitchInspection.Evaluate(_grid, _mask, _liner.Strokes, _a.Ideal, _a.LineParams, standard, _covered);
                int fee = Mathf.RoundToInt(_contract.baseMatchFee * DayEvents.PayMultiplier(plan, _a.Events));
                Settle(fee, ref log);
                MatchDamageGenerator.Apply(_grid, _mask, _a.Damage.ToParams(_a.Stadium),
                    MatchDamageGenerator.MatchSeed((uint)_a.Stadium.initialStateSeed, day));
            }
            else if (plan.Event == DayEventKind.YouthTraining)
            {
                DayEvents.Train(_grid, _mask, DayEvents.TrainingZone(plan.Seed, PitchHalf, _a.Events, out _),
                    _a.Damage.ToParams(_a.Stadium), _a.Events, plan.Seed);
            }

            DayEndParams growth = _a.Growth.ToParams();
            growth.PaintFadePerDay *= Mathf.Clamp01(_linerDef.paintFadeMultiplier);
            NightPipeline.Run(_grid.Cells, _grid.Width, _grid.Height, _a.Growth.ToErosionParams(), growth,
                (uint)_a.Stadium.initialStateSeed, day);
            log.Balance = _ledger.Balance;
            return log;
        }

        private Vector2 PitchHalf => new Vector2(_a.Stadium.pitchLengthM, _a.Stadium.pitchWidthM) * 0.5f;

        /// <summary>The same season with neither hard weather nor events (what they cost is the difference).</summary>
        private DayPlan CalmDay(int day) => new DayPlan
        {
            Day = day, Weather = (math.hash(new uint2(_seed, (uint)day)) & 1u) == 0u ? WeatherKind.Clear : WeatherKind.Cloudy, Seed = 1u
        };

        private void Settle(int fee, ref BalanceDayLog log)
        {
            MatchSettlement delta = _ledger.SettleMatch(log.Scores.Grade, fee, _contract.gradeMultipliers,
                _contract.promotionMinGrade, _contract.promotionMatchesRequired, _contract.nextContract != null);
            log.Income = delta.Income;
            log.Promoted = delta.PromotionEarned;
        }

        // --------------------------------------------------------------- shop

        private int PriceOf(int offer) => ShopCatalogSO.PriceOf(_a.Catalog.Get(offer).upgrade);

        private PurchaseResult StateOf(int offer)
        {
            ShopCatalogSO.Offer o = _a.Catalog.Get(offer);
            return ShopRules.Evaluate(_ledger.Balance, PriceOf(offer), ShopCatalogSO.UnlockTierOf(o.upgrade), _contract.Tier,
                _ledger.Owns(offer), true, o.requiresOffer < 0 || _ledger.Owns(o.requiresOffer));
        }

        /// <summary>An unlocked offer that two good matches pay for.</summary>
        private bool HasGoal()
        {
            for (int k = 0; k < _a.Catalog.Count; k++)
            {
                PurchaseResult r = StateOf(k);
                if (r == PurchaseResult.Ok
                    || (r == PurchaseResult.InsufficientFunds && PriceOf(k) - _ledger.Balance <= 2 * _contract.baseMatchFee))
                {
                    return true;
                }
            }
            return false;
        }

        private string Shop(int day, SeasonRun run)
        {
            string bought = "";
            foreach (int k in _p.ShoppingOrder)
            {
                if (StateOf(k) != PurchaseResult.Ok)
                {
                    continue;
                }
                if (_p.SavesForMower && k != 0 && k != 5 && !_ledger.Owns(5))
                {
                    // Only what still leaves the next mower payable after the next match (a B).
                    int mower = _ledger.Owns(0) ? 5 : 0;
                    int next = _contract.Tier >= 2 || mower == 0 ? _contract.baseMatchFee : 0;
                    if (_ledger.Balance - PriceOf(k) + next < PriceOf(mower) - (_contract.Tier == 1 && mower == 5 ? 2 * _a.Contract2.baseMatchFee : 0))
                    {
                        continue;
                    }
                }
                ShopCatalogSO.Offer o = _a.Catalog.Get(k);
                if (_ledger.TryPurchase(k, _a.Catalog.Count, PriceOf(k), ShopCatalogSO.UnlockTierOf(o.upgrade), _contract.Tier,
                    o.requiresOffer) == PurchaseResult.Ok)
                {
                    run.BoughtOn[k] = day;
                    Equip(o.upgrade);
                    bought += (bought.Length > 0 ? ", " : "") + o.displayName;
                }
            }
            _tank.Refill(); // full every morning
            return bought;
        }

        private void Equip(ScriptableObject upgrade)
        {
            switch (upgrade)
            {
                case ToolDefinitionSO m: _mower = m; _tank.SetCapacity(_a.Fuel.SecondsFor(m)); break;
                case LinerToolDefinitionSO l: _linerDef = l; _liner.SetDefinition(l); break;
                case HoseToolDefinitionSO h: _hose = h; break;
                case RepairToolDefinitionSO f: _forkDef = f; break;
                case SprinklerDefinitionSO s: _sprinkler = s; break;
            }
        }

        // ------------------------------------------------------------- repair

        /// <summary>
        /// Worst spot first, then always the nearest damaged one. Same rate and
        /// radius as RepairTool (RepairBrush), one held aim at a time.
        /// </summary>
        private float Repair(int threshold, float budget)
        {
            var rule = new RepairParams
            {
                ReseedAboveDamage = _forkDef.reseedAboveDamage, RegrowHeightMm = _forkDef.regrowHeightMm,
                RegrowthNights = (byte)_forkDef.regrowthNights, HealthFloorOnRepair = (byte)_forkDef.healthFloorOnRepair
            };
            var candidates = new List<int>();
            int at = -1;
            int worst = threshold;
            for (int i = 0; i < _c.Length; i++)
            {
                if (_mask[i] && _c[i].Damage > threshold)
                {
                    candidates.Add(i);
                    if (_c[i].Damage > worst)
                    {
                        worst = _c[i].Damage;
                        at = i;
                    }
                }
            }
            float seconds = 0f;
            var cells = new List<Vector2Int>();
            int width = _grid.Width;
            bool first = true;
            while (candidates.Count > 0 && seconds < budget)
            {
                int bestK = 0;
                int best = int.MaxValue;
                for (int k = 0; k < candidates.Count; k++)
                {
                    int dx = candidates[k] % width - at % width;
                    int dy = candidates[k] / width - at / width;
                    int d2 = dx * dx + dy * dy;
                    if (d2 < best)
                    {
                        best = d2;
                        bestK = k;
                    }
                }
                int pick = candidates[bestK];
                candidates[bestK] = candidates[candidates.Count - 1];
                candidates.RemoveAt(candidates.Count - 1);
                if (_c[pick].Damage <= threshold)
                {
                    continue;
                }
                Vector3 target = SpotCentre(pick, threshold);
                if (!first)
                {
                    float walk = Vector3.Distance(target, _grid.CellToWorldCenter(at % width, at / width)) - _forkDef.maxRangeM;
                    seconds += Mathf.Max(0f, walk) / SprintSpeed;
                }
                first = false;
                CapsuleCells.Collect(_grid, target, target, _forkDef.repairRadiusM, cells);
                int most = 0;
                foreach (Vector2Int v in cells)
                {
                    most = Mathf.Max(most, _c[_grid.IndexOf(v.x, v.y)].Damage);
                }
                float hold = Mathf.Ceil(most / _forkDef.repairRatePerSec / RepairDt) * RepairDt + 0.25f / Mathf.Max(0.5f, _p.Use);
                if (seconds + hold > budget)
                {
                    break;
                }
                seconds += hold;
                foreach (Vector2Int v in cells)
                {
                    int i = _grid.IndexOf(v.x, v.y);
                    _c[i] = RepairBrush.Apply(_c[i], 100, rule).Cell;
                }
                at = pick;
            }
            return Mathf.Min(seconds, budget);
        }

        private Vector3 SpotCentre(int cell, int threshold)
        {
            int wx = cell % _grid.Width;
            int wy = cell / _grid.Width;
            float sx = 0f, sz = 0f, sw = 0f;
            for (int y = Mathf.Max(0, wy - 2); y <= Mathf.Min(_grid.Height - 1, wy + 2); y++)
            {
                for (int x = Mathf.Max(0, wx - 2); x <= Mathf.Min(_grid.Width - 1, wx + 2); x++)
                {
                    int i = _grid.IndexOf(x, y);
                    int d = _c[i].Damage;
                    if (_mask[i] && d > threshold)
                    {
                        Vector3 c = _grid.CellToWorldCenter(x, y);
                        sx += c.x * d;
                        sz += c.z * d;
                        sw += d;
                    }
                }
            }
            return new Vector3(sx / sw, 0f, sz / sw);
        }

        // -------------------------------------------------------------- lines

        private static float SpeedOf(float multiplier) => WalkSpeed * (multiplier > 0f ? multiplier : 1f);

        /// <summary>
        /// Paints the lines that are missing or will be too pale at the match,
        /// palest first, as far as the time goes. Going over a pale line again
        /// adds a stroke to the record, as in the game.
        /// </summary>
        private float Lines(in InspectionStandard s, int untilMatch, float budget)
        {
            Push();
            float fade = untilMatch * _a.Growth.paintFadePerDay * _linerDef.paintFadeMultiplier;
            float enough = s.LineFreshPaintFullCredit * (_p.Plans ? 1f : 0.85f);
            var pale = new List<(float paint, int element)>();
            for (int e = 0; e < _a.Tour.Count; e++)
            {
                float paint = PitchInspection.MeanPaintAt(_grid, _a.Tour[e]) - fade;
                if (paint < enough)
                {
                    pale.Add((paint, e));
                }
            }
            if (pale.Count == 0)
            {
                return 0f;
            }
            if (pale.Count == _a.Tour.Count)
            {
                _liner.ClearStrokes();
            }
            pale.Sort((x, y) => Mathf.Abs(x.paint - y.paint) > 5f ? x.paint.CompareTo(y.paint) : x.element.CompareTo(y.element));
            float wobble = _p.LineWobbleCm * (_linerDef.snapToGuideM > 0f ? 0.25f : 1f);
            float seconds = 0f;
            Vector2 previousEnd = default;
            foreach ((float _, int e) in pale)
            {
                Vector2[] p = _a.Tour[e];
                float cost = BalanceAssets.Length(p) / SpeedOf(_linerDef.moveSpeedMultiplier)
                    + (seconds > 0f ? Vector2.Distance(previousEnd, p[0]) / SprintSpeed : 0f);
                if (seconds + cost > budget)
                {
                    continue;
                }
                InspectionTestUtil.PaintAlong(_liner, _grid, Wobbly(p, wobble), 0.4f);
                seconds += cost;
                previousEnd = p[p.Length - 1];
            }
            Pull();
            return seconds;
        }

        /// <summary>The line as this player draws it: a slow drift around the ideal, mean distance in cm.</summary>
        private Vector2[] Wobbly(Vector2[] p, float meanCm)
        {
            uint seed = _random.NextUInt();
            var points = new List<Vector2>();
            float along = 0f;
            for (int k = 0; k < p.Length - 1; k++)
            {
                Vector2 step = p[k + 1] - p[k];
                float length = step.magnitude;
                if (length < 1e-4f)
                {
                    continue;
                }
                Vector2 normal = new Vector2(-step.y, step.x) / length;
                int parts = Mathf.Max(1, Mathf.CeilToInt(length / 0.75f));
                for (int n = 0; n < parts; n++)
                {
                    float t = n / (float)parts;
                    // |noise| averages about a third of its range.
                    float offset = ValueNoise.Signed((along + t * length) / 3f, 0.5f, seed) * meanCm * 0.03f;
                    points.Add(p[k] + step * t + normal * offset);
                }
                along += length;
            }
            points.Add(p[p.Length - 1]);
            return points.ToArray();
        }

        // -------------------------------------------------------------- water

        private int EveningMoisture(int i, int moisture)
        {
            return DayMoisture.Apply((byte)moisture, _delta[Classes[i]]);
        }

        private byte[] Classes => _a.Classes[Mathf.Min(1, _contract.Tier - 1)];

        /// <summary>The weather up to a time of the day; the hours after it stay in <see cref="_delta"/>.</summary>
        private void PassTime(float to01)
        {
            to01 = Mathf.Clamp(to01, _weatherAt, 1f);
            ReadMoisture();
            PitchMoistureSim.ApplyWeather(_bytes, Classes, _step, _moisture, _weatherAt, to01);
            WriteMoisture();
            _weatherAt = to01;
            _moisture.Fill(_delta, to01, 1f);
        }

        /// <summary>"Günü Bitir": the same step as PitchController.FinishMoistureDay.</summary>
        private void FinishDay()
        {
            ReadMoisture();
            PitchMoistureSim.FinishDay(_bytes, _scratch, Classes, _step, _moisture, _grid.Width, _grid.Height,
                _weatherAt, _weatherAt, 0f, 0.25f, DayLengthSeconds, 0f);
            WriteMoisture();
            _weatherAt = 1f;
        }

        private void ReadMoisture()
        {
            for (int i = 0; i < _c.Length; i++)
            {
                _bytes[i] = _c[i].Moisture;
            }
        }

        private void WriteMoisture()
        {
            for (int i = 0; i < _c.Length; i++)
            {
                _c[i].Moisture = _bytes[i];
            }
        }

        private static float DoseRate(HoseToolDefinitionSO hose)
        {
            float r = hose.coneRadiusM;
            return Mathf.PI * r * r * hose.pressureStepsLPerSec[hose.pressureStepsLPerSec.Length - 1] * hose.moisturePerLiter;
        }

        /// <summary>Sprinklers on their spots first, the hose for the rest.</summary>
        private float Water(in InspectionStandard s, float budget)
        {
            float target = s.MoistureMin + WaterMargin;
            float seconds = 0f;
            if (_sprinkler != null)
            {
                seconds += Sprinkle(target, budget);
            }
            float rate = DoseRate(_hose) * _p.MowEfficiency;
            foreach (int[] row in _rows)
            {
                foreach (int i in row)
                {
                    float dose = target - EveningMoisture(i, _c[i].Moisture);
                    if (dose <= 0f)
                    {
                        continue;
                    }
                    float cost = _cellArea * dose / rate;
                    if (seconds + cost > budget)
                    {
                        return seconds;
                    }
                    seconds += cost;
                    _c[i].Moisture = (byte)Mathf.Min(100, _c[i].Moisture + Mathf.CeilToInt(dose));
                }
            }
            return seconds;
        }

        /// <summary>
        /// Puts the sprinklers on the driest of 24 spots, one after another: a
        /// spot runs until its middle cell value is right, so its wet half gets
        /// a little too much.
        /// </summary>
        private float Sprinkle(float target, float budget)
        {
            float handling = 2f * _sprinkler.handlingSeconds + SprinklerWalkM / SprintSpeed;
            float freeSeconds = _sprinkler.count * DayLengthSeconds * _p.Use;
            float seconds = 0f;
            int[][] spots = _a.SprinklerSpots;
            var need = new float[spots.Length];
            for (int k = 0; k < need.Length; k++)
            {
                need[k] = MeanDose(spots[k], target);
            }
            while (true)
            {
                int best = -1;
                float bestDose = 2f;
                for (int k = 0; k < need.Length; k++)
                {
                    if (need[k] > bestDose)
                    {
                        bestDose = need[k];
                        best = k;
                    }
                }
                float run = bestDose / _sprinkler.moisturePerSecond;
                if (best < 0 || seconds + handling > budget || freeSeconds < run + handling)
                {
                    return seconds;
                }
                need[best] = 0f;
                seconds += handling;
                freeSeconds -= run + handling;
                foreach (int i in spots[best])
                {
                    _c[i].Moisture = (byte)Mathf.Min(100, _c[i].Moisture + Mathf.CeilToInt(bestDose));
                }
            }
        }

        private float MeanDose(int[] cells, float target)
        {
            float dose = 0f;
            foreach (int i in cells)
            {
                dose += target - EveningMoisture(i, _c[i].Moisture);
            }
            return dose / cells.Length;
        }

        private int FloodedCells()
        {
            int n = 0;
            for (int i = 0; i < _c.Length; i++)
            {
                if (_mask[i] && _c[i].Moisture > _forkDef.drainAboveMoisture)
                {
                    n++;
                }
            }
            return n;
        }

        private float DrainSecondsFor(int flooded)
        {
            float disc = Mathf.PI * _forkDef.drainRadiusM * _forkDef.drainRadiusM * 0.65f;
            float aims = flooded * _cellArea / disc;
            // One aim: up to 15 units of standing water, then the next step; plus the walk between low spots.
            return flooded == 0 ? 0f : aims * (15f / _forkDef.drainRatePerSec + 0.5f) + _a.Weather.lowSpotCount * 4f;
        }

        private float DrainCost()
        {
            int flooded = 0;
            for (int i = 0; i < _c.Length; i++)
            {
                if (_mask[i] && EveningMoisture(i, _c[i].Moisture) > _forkDef.drainAboveMoisture)
                {
                    flooded++;
                }
            }
            return DrainSecondsFor(flooded);
        }

        private float Drain()
        {
            float seconds = DrainSecondsFor(FloodedCells());
            for (int i = 0; i < _c.Length; i++)
            {
                RepairBrush.Drain(ref _c[i], 100, _forkDef.drainAboveMoisture, _forkDef.drainToMoisture);
            }
            return seconds;
        }

        // --------------------------------------------------------------- mow

        private static float HeightValue(float h, in InspectionStandard s)
        {
            float band = PitchInspection.RangeCellScore(h, s.HeightMinMm, s.HeightMaxMm, s.HeightToleranceMm);
            bool ideal = h >= s.IdealHeightMinMm && h <= s.IdealHeightMaxMm;
            return s.HeightBandWeight * band + (ideal ? 1f - s.HeightBandWeight : 0f);
        }

        /// <summary>Mows row by row; returns the seconds used with basket and fuel stops.</summary>
        private float Mow(in InspectionStandard s, int untilMatch, float budget, float clippings, ref BalanceDayLog log)
        {
            if (budget <= 0f)
            {
                return 0f;
            }
            CutStressParams stress = _mower.ToCutStress();
            float growth = _a.Growth.baseGrowthMmPerDay * _a.Growth.seasonMultiplier * 0.7f * untilMatch;
            // The step that is inside the ideal window at match time, as low as possible.
            float[] steps = _mower.cutHeightStepsMm;
            float wish = steps[steps.Length - 1];
            for (int k = steps.Length - 1; k >= 0; k--)
            {
                float atMatch = steps[k] + (_p.Plans ? growth : 0f);
                if (atMatch >= s.IdealHeightMinMm && steps[k] >= s.HeightMinMm)
                {
                    wish = steps[k];
                }
            }

            var order = new List<(float gain, int row, float cut)>(_rows.Length);
            for (int r = 0; r < _rows.Length; r++)
            {
                float sum = 0f;
                float tallest = 0f;
                foreach (int i in _rows[r])
                {
                    float h = _c[i].GrassHeightMm;
                    sum += h;
                    tallest = Mathf.Max(tallest, h);
                }
                float mean = sum / _rows[r].Length;
                float safe = CutStress.SafeStepMm(tallest, steps, stress);
                float cut = _random.NextFloat() < _p.FollowsSafeCut ? Mathf.Max(wish, safe) : wish;
                if (mean <= cut + 0.5f)
                {
                    continue;
                }
                float gain = mean;
                if (_p.Plans)
                {
                    gain = HeightValue(cut + growth, s) - HeightValue(mean + growth, s);
                    // A first cut also opens the way to the lower one later.
                    if (untilMatch > 0 && cut > wish)
                    {
                        gain += 0.15f;
                    }
                    if (gain <= 0.01f)
                    {
                        continue;
                    }
                }
                order.Add((gain, r, cut));
            }
            order.Sort((x, y) => Mathf.Abs(y.gain - x.gain) > 0.02f ? y.gain.CompareTo(x.gain) : x.row.CompareTo(y.row));

            float rowsPerPass = _mower.mowWidthM / _a.Stadium.cellSizeM * _p.MowEfficiency;
            float speed = SpeedOf(_mower.moveSpeedMultiplier);
            float spent = 0f;
            int cellsCut = 0;
            foreach ((float _, int r, float cut) in order)
            {
                int[] row = _rows[r];
                float cutting = row.Length * _a.Stadium.cellSizeM / speed / rowsPerPass;
                float rowTime = cutting + TurnSeconds / rowsPerPass;
                if (_tank.Seconds < cutting && !_tank.IsUnlimited)
                {
                    float stop = _a.Fuel.refuelHoldSeconds + RefuelWalkM / speed;
                    if (spent + stop + rowTime > budget)
                    {
                        break;
                    }
                    _tank.Refill();
                    log.Refuels++;
                    log.FuelSeconds += stop;
                    spent += stop;
                }
                if (spent + rowTime > budget)
                {
                    break;
                }
                spent += rowTime;
                log.MowSeconds += rowTime;
                _tank.Burn(cutting);
                var p = new MowCutParams { CutHeightMm = cut, MoveDir = Vector2.right, Stress = stress };
                foreach (int i in row)
                {
                    MowCutResult result = MowSweep.ApplyCut(_c[i], p);
                    _c[i] = result.Cell;
                    _basket += result.CutMm * _cellArea * _mower.clippingsLPerM2PerMm * clippings;
                }
                cellsCut += row.Length;
                while (_basket >= _mower.basketCapacityL)
                {
                    _basket -= _mower.basketCapacityL;
                    log.BasketFills++;
                    log.BasketSeconds += _mower.basketEmptySeconds;
                    spent += _mower.basketEmptySeconds;
                }
            }
            log.MowedShare = cellsCut / (float)_a.PitchCells;
            return spent;
        }

        // ------------------------------------------------- work against time

        /// <summary>Seconds to fork one normal match out of a mown pitch.</summary>
        public static float RepairAfterMatch(BalanceAssets a, ContractSO contract, RepairToolDefinitionSO fork)
        {
            using (var sim = new SeasonSim(a, PlayerProfile.Good(), 1u))
            {
                InspectionTestUtil.FillAll(sim._grid, contract.league.idealHeightMaxMm, 50);
                MatchDamageGenerator.Apply(sim._grid, sim._mask, a.Damage.ToParams(a.Stadium), 7u);
                sim._forkDef = fork;
                sim.Pull();
                return sim.Repair(contract.league.damageCellThreshold, 100000f);
            }
        }

        /// <summary>
        /// Everything on the whole pitch once per match cycle against the time
        /// of a cycle, played without waste: mowing, water for a dry match day,
        /// lines, repair after a match.
        /// </summary>
        public static float WorkRatio(BalanceAssets a, bool fullSet, out string parts)
        {
            ToolDefinitionSO m = fullSet ? a.StadiumMower : a.Mower;
            LinerToolDefinitionSO l = fullSet ? a.LaserLiner : a.Liner;
            HoseToolDefinitionSO h = fullSet ? a.RainGun : a.Hose;
            ContractSO contract = fullSet ? a.Contract2 : a.Contract1;
            float area = a.Stadium.pitchLengthM * a.Stadium.pitchWidthM;
            float mow = area / (m.mowWidthM * SpeedOf(m.moveSpeedMultiplier)) + a.Stadium.pitchWidthM / m.mowWidthM * TurnSeconds;
            mow += mow / a.Fuel.SecondsFor(m) * (a.Fuel.refuelHoldSeconds + RefuelWalkM / SpeedOf(m.moveSpeedMultiplier));
            float evaporation = a.Weather.clear.evaporationPerDay;
            float lerp = a.Growth.overnightMoistureLerp;
            float steadyMorning = a.Growth.overnightMoistureTarget - (1f - lerp) * evaporation / lerp;
            float dose = Mathf.Max(0f, contract.league.moistureTargetMin + WaterMargin + evaporation - steadyMorning);
            float watered = area;
            float water = 0f;
            if (fullSet)
            {
                SprinklerDefinitionSO s = a.SprinklerFour;
                float handling = 2f * s.handlingSeconds + SprinklerWalkM / SprintSpeed;
                int spots = Mathf.Min(24, Mathf.FloorToInt(s.count * DayLengthSeconds / (dose / s.moisturePerSecond + handling)));
                water += spots * handling;
                watered = Mathf.Max(0f, area - spots * area / 24f);
            }
            water += watered * dose / DoseRate(h);
            // Paint that is still fresh enough after a cycle is not painted again.
            float nights = (100f - contract.league.lineFreshPaintFullCredit) / (a.Growth.paintFadePerDay * l.paintFadeMultiplier);
            float lines = (a.LineLengthM / SpeedOf(l.moveSpeedMultiplier) + a.LineTransitM / SprintSpeed) / Mathf.Max(1, Mathf.FloorToInt(nights / 3f));
            float repair = RepairAfterMatch(a, contract, fullSet ? a.WideFork : a.Fork);
            float work = mow + water + lines + repair;
            float ratio = work / (3f * DayLengthSeconds);
            parts = $"{mow:0} | {water:0} | {lines:0} | {repair:0} | {work:0} | **{ratio:0.00}**";
            return ratio;
        }
    }
}
