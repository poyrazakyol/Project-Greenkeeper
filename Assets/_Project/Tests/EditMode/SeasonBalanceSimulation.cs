using System;
using System.Collections.Generic;
using System.Text;
using Greenkeeper.Core;
using Greenkeeper.EditorTools;
using Greenkeeper.Gameplay;
using Greenkeeper.Pitch;
using Greenkeeper.Tools;
using Unity.Collections;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Greenkeeper.Tests
{
    /// <summary>
    /// M.8.5a balance harness: plays whole seasons on the real pitch grid with
    /// the real data assets and the real pure cores (MowSweep, LinerTool,
    /// RepairTool, MatchDamageGenerator, NightPipeline, PitchInspection).
    /// Only the player is modelled: a deterministic priority policy that spends
    /// a fixed share of every 8-minute day.
    ///
    /// Time model (documented approximations):
    /// - Work moves at walk × the tool's moveSpeedMultiplier (sprint is locked
    ///   while a push tool is in use, M.8.5a rule); transits move at sprint.
    /// - Mowing: rows of cells along the pitch length; a pass of width w covers
    ///   w / cellSize rows; every pass ends with a turn. Basket emptying costs
    ///   the definition's basketEmptySeconds per fill.
    /// - Lines: painted exactly along the ideal layout (a skilled player with the
    ///   guide), element by element, transits between elements at sprint.
    /// - Hose: max pressure; a moving disc of radius r delivers the dose d at
    ///   π r² · flow · moisturePerLiter / d m² per second (same formula as the
    ///   per-cell add in HoseTool: every cell inside the disc gains flow · mpl / s).
    /// - Repair: the real RepairTool, worst spot first (RepairCalibrationTests
    ///   aiming), plus the walk between spots beyond the fork's reach at sprint.
    /// - Evaporation: the daily total in one step at day end (the in-day rate is
    ///   linear, so the order of watering and drying does not matter).
    ///   Moisture diffusion is skipped (it conserves the total).
    /// </summary>
    internal sealed class BalanceToolSet
    {
        public string Name;
        public ToolDefinitionSO Mower;
        public LinerToolDefinitionSO Liner;
        public HoseToolDefinitionSO Hose;

        public float MowSpeed => BalanceSim.WalkSpeed * Multiplier(Mower.moveSpeedMultiplier);
        public float LineSpeed => BalanceSim.WalkSpeed * Multiplier(Liner.moveSpeedMultiplier);
        public float MaxFlow => Hose.pressureStepsLPerSec[Hose.pressureStepsLPerSec.Length - 1];

        private static float Multiplier(float m) => m > 0f ? m : 1f;
    }

    internal sealed class BalanceAssets : IDisposable
    {
        public StadiumDefinitionSO Stadium;
        public GrassGrowthProfileSO Growth;
        public MatchDamageProfileSO Damage;
        public RepairToolDefinitionSO Fork;
        public LineLayoutSO Layout;
        public IdealLine[] Ideal;
        public LineScoreParams LineParams;
        public ContractSO Contract1;
        public ContractSO Contract2;
        public BalanceToolSet Base;
        public BalanceToolSet Pro;
        public BalanceToolSet Elite;

        private readonly List<Object> _owned = new List<Object>();

        public const string StadiumPath = "Assets/_Project/Data/Stadium_Default.asset";
        public const string LineLayoutPath = "Assets/_Project/Data/LineLayout_Default.asset";

        public static BalanceAssets Load()
        {
            var a = new BalanceAssets
            {
                Stadium = Load<StadiumDefinitionSO>(StadiumPath),
                Growth = Load<GrassGrowthProfileSO>(StadiumSceneBuilder.GrowthProfileAssetPath),
                Damage = Load<MatchDamageProfileSO>(StadiumSceneBuilder.MatchDamageProfilePath),
                Fork = Load<RepairToolDefinitionSO>(StadiumSceneBuilder.RepairDefinitionPath),
                Layout = Load<LineLayoutSO>(LineLayoutPath),
                Contract1 = Load<ContractSO>(StadiumSceneBuilder.ContractTier1Path),
                Contract2 = Load<ContractSO>(StadiumSceneBuilder.ContractTier2Path)
            };
            a.Ideal = a.Layout.BuildIdeal();
            a.LineParams = a.Layout.ToScoreParams();
            a.Base = new BalanceToolSet
            {
                Name = "Taban",
                Mower = Load<ToolDefinitionSO>(StadiumSceneBuilder.MowerDefinitionAssetPath),
                Liner = Load<LinerToolDefinitionSO>(StadiumSceneBuilder.LinerDefinitionAssetPath),
                Hose = Load<HoseToolDefinitionSO>(StadiumSceneBuilder.HoseDefinitionAssetPath)
            };
            a.Pro = new BalanceToolSet
            {
                Name = "Pro",
                Mower = Load<ToolDefinitionSO>(StadiumSceneBuilder.MowerProDefinitionPath),
                Liner = Load<LinerToolDefinitionSO>(StadiumSceneBuilder.LinerProDefinitionPath),
                Hose = Load<HoseToolDefinitionSO>(StadiumSceneBuilder.HoseProDefinitionPath)
            };
            a.Elite = a.BuildEliteInMemory();
            return a;
        }

        /// <summary>
        /// M.8.5b Elite candidates, in memory only (the assets come with M.8.5b):
        /// Pro body, mowing ×2.3 with a 100 L basket; liner ×1.6, fade ×0.3;
        /// hose 4/10/16 L/s.
        /// </summary>
        private BalanceToolSet BuildEliteInMemory()
        {
            var mower = Object.Instantiate(Pro.Mower);
            mower.moveSpeedMultiplier = 2.3f;
            mower.basketCapacityL = 100f;
            var liner = Object.Instantiate(Pro.Liner);
            liner.moveSpeedMultiplier = 1.6f;
            liner.paintFadeMultiplier = 0.3f;
            var hose = Object.Instantiate(Pro.Hose);
            hose.pressureStepsLPerSec = new[] { 4f, 10f, 16f };
            _owned.Add(mower);
            _owned.Add(liner);
            _owned.Add(hose);
            return new BalanceToolSet { Name = "Elite", Mower = mower, Liner = liner, Hose = hose };
        }

        /// <summary>
        /// Swap the tunable assets for in-memory copies (fork, match damage,
        /// growth, both contracts with their leagues, hoses) so a probe can
        /// try values without touching the asset files.
        /// </summary>
        public void MakeTunable()
        {
            Fork = Own(Object.Instantiate(Fork));
            Damage = Own(Object.Instantiate(Damage));
            Growth = Own(Object.Instantiate(Growth));
            ContractSO c2 = Own(Object.Instantiate(Contract2));
            c2.league = Own(Object.Instantiate(Contract2.league));
            ContractSO c1 = Own(Object.Instantiate(Contract1));
            c1.league = Own(Object.Instantiate(Contract1.league));
            c1.nextContract = c2;
            Contract1 = c1;
            Contract2 = c2;
            Base.Hose = Own(Object.Instantiate(Base.Hose));
            Pro.Hose = Own(Object.Instantiate(Pro.Hose));
            Elite.Hose = Own(Elite.Hose);
        }

        private T Own<T>(T o) where T : Object
        {
            if (!_owned.Contains(o))
            {
                _owned.Add(o);
            }
            return o;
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

        private static T Load<T>(string path) where T : Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset == null)
            {
                throw new InvalidOperationException($"Balance asset missing: {path} (run the scene builder).");
            }
            return asset;
        }
    }

    internal struct BalancePolicy
    {
        /// <summary>Share of the 480 s day the player spends working (the rest is looking around, menus, idling).</summary>
        public float UseFraction;
        /// <summary>Share of the match-day budget left after repair and lines that goes to the hose.</summary>
        public float WaterShare;
        /// <summary>When ≥ 2 nights remain before the match, cut one step below the ideal window (it grows into it).</summary>
        public bool AdaptiveCut;
        /// <summary>Season flow: buy upgrades (mower → hose → liner) as soon as they are affordable.</summary>
        public bool BuyUpgrades;
        /// <summary>
        /// Also fork the sub-threshold wear (damage &gt; threshold − wearMax). Wear never heals
        /// on its own, so without this the next match stacks on it and crosses the threshold.
        /// </summary>
        public bool CleanWear;

        public override string ToString() =>
            $"kullanım %{UseFraction * 100f:0} · sulama payı %{WaterShare * 100f:0}{(AdaptiveCut ? " · uyarlamalı kesim" : "")}{(CleanWear ? " · aşınma da" : "")}";
    }

    internal struct BalanceDayLog
    {
        public int Day;
        public int Tier;
        public string Tools;
        public float Budget;
        public float RepairSeconds;
        public float LineSeconds;
        public float WaterSeconds;
        public float MowSeconds;
        public float BasketSeconds;
        public int BasketFills;
        public bool IsMatch;
        public InspectionScores Scores;
        public int Income;
        public int Balance;
        public string Bought;
        public bool Promoted;

        public float Used => RepairSeconds + LineSeconds + WaterSeconds + MowSeconds + BasketSeconds;
    }

    /// <summary>One simulated pitch + player. Dispose to free the native grid.</summary>
    internal sealed class BalanceSim : IDisposable
    {
        public const float DayLengthSeconds = 480f;
        public const float WalkSpeed = 3.5f;     // FirstPersonController._walkSpeed default
        public const float SprintSpeed = 6f;     // FirstPersonController._sprintSpeed default
        public const float TurnSeconds = 1f;     // end-of-stripe turn
        public const float EvaporationPerDay = 18f; // PitchController._moistureEvaporationPerDay default
        public const float RepairDt = 1f / 30f;
        public const float UiSecondsPerDay = 20f; // report card + morning summary + shop glance
        public const float WaterTargetMargin = 3f; // aim this far inside the league's moisture minimum

        private readonly BalanceAssets _a;
        private readonly BalancePolicy _policy;
        private readonly PitchGrid _grid;
        private readonly bool[] _mask;
        private readonly int[][] _rows;
        private readonly float _cellSize;
        private readonly LinerTool _liner;
        private readonly RepairTool _fork;
        private readonly List<Vector2Int> _scratch = new List<Vector2Int>();
        private float _basketLevel;

        // Metrics
        private readonly int[] _mowedDay;
        private readonly bool[] _wateredToday;
        private double _dwellNightsSum;
        private int _dwellCount;
        private double _growthWateredSum, _growthDrySum;
        private int _growthWateredCount, _growthDryCount;
        private double _clippingsL;

        public readonly List<BalanceDayLog> Log = new List<BalanceDayLog>();
        public ContractSO Contract { get; private set; }
        public ContractInfo Info { get; private set; }
        public BalanceToolSet Tools { get; private set; }
        public int Balance { get; private set; }
        public int Streak { get; private set; }
        public bool OwnsMowerPro, OwnsHosePro, OwnsLinerPro;

        public float AverageDwellNights => _dwellCount > 0 ? (float)(_dwellNightsSum / _dwellCount) : 0f;
        public float AverageGrowthWatered => _growthWateredCount > 0 ? (float)(_growthWateredSum / _growthWateredCount) : 0f;
        public float AverageGrowthDry => _growthDryCount > 0 ? (float)(_growthDrySum / _growthDryCount) : 0f;
        public double ClippingsLiters => _clippingsL;

        public BalanceSim(BalanceAssets assets, BalancePolicy policy, ContractSO contract, BalanceToolSet tools)
        {
            _a = assets;
            _policy = policy;
            _grid = PitchGrid.CreateCentered(assets.Stadium, Allocator.Persistent);
            PitchGridInitializer.Initialize(_grid, assets.Stadium.ToInitParams());
            _mask = PitchInspection.BuildPitchMask(_grid, assets.Stadium.pitchLengthM, assets.Stadium.pitchWidthM);
            _cellSize = assets.Stadium.cellSizeM;
            _rows = BuildRows();
            _liner = new LinerTool(tools.Liner);
            _fork = new RepairTool(assets.Fork);
            _mowedDay = new int[_grid.CellCount];
            for (int i = 0; i < _mowedDay.Length; i++)
            {
                _mowedDay[i] = -1;
            }
            _wateredToday = new bool[_grid.CellCount];
            Contract = contract;
            Info = contract.ToInfo(1);
            Tools = tools;
        }

        public void Dispose() => _grid.Dispose();

        public InspectionStandard Standard => Contract.league.ToStandard();

        private int[][] BuildRows()
        {
            var rows = new List<int[]>();
            for (int y = 0; y < _grid.Height; y++)
            {
                var row = new List<int>();
                for (int x = 0; x < _grid.Width; x++)
                {
                    int i = _grid.IndexOf(x, y);
                    if (_mask[i])
                    {
                        row.Add(i);
                    }
                }
                if (row.Count > 0)
                {
                    rows.Add(row.ToArray());
                }
            }
            return rows.ToArray();
        }

        public int PitchCellCount
        {
            get
            {
                int n = 0;
                foreach (int[] r in _rows) n += r.Length;
                return n;
            }
        }

        /// <summary>Switch contract (promotion) on the morning of <paramref name="startDay"/>.</summary>
        public void AcceptContract(ContractSO contract, int startDay)
        {
            Contract = contract;
            Info = contract.ToInfo(startDay, true);
            Streak = 0;
        }

        public void SetTools(BalanceToolSet tools)
        {
            Tools = tools;
            _liner.SetDefinition(tools.Liner);
        }

        // ---------------------------------------------------------------- day

        public BalanceDayLog RunDay(int day, BalanceToolSet proSet = null)
        {
            var log = new BalanceDayLog { Day = day, Tier = Contract.Tier, Bought = "" };
            if (_policy.BuyUpgrades && proSet != null)
            {
                log.Bought = BuyUpgrades(proSet);
            }
            log.Tools = Tools.Name;
            log.Budget = _policy.UseFraction * DayLengthSeconds;
            int untilMatch = MatchCalendar.DaysUntilNextMatch(day, Info);
            log.IsMatch = untilMatch == 0;
            InspectionStandard s = Standard;
            Array.Clear(_wateredToday, 0, _wateredToday.Length);

            float left = log.Budget;
            int repairTarget = _policy.CleanWear
                ? Mathf.Max(1, s.DamageCellThreshold - Mathf.RoundToInt(_a.Damage.wearMax * _a.Damage.intensity))
                : s.DamageCellThreshold;
            log.RepairSeconds = Repair(repairTarget, left);
            left -= log.RepairSeconds;

            if (log.IsMatch)
            {
                log.LineSeconds = LinesIfNeeded(s, left);
                left -= log.LineSeconds;
                float water = left * Mathf.Clamp01(_policy.WaterShare);
                log.WaterSeconds = Water(s, water);
                left -= log.WaterSeconds;
            }

            Mow(s, day, untilMatch, left, ref log);

            // Day end: evaporation, inspection, match, night.
            Evaporate();
            if (log.IsMatch)
            {
                log.Scores = PitchInspection.Evaluate(_grid, _mask, _liner.Strokes, _a.Ideal, _a.LineParams, s);
                float multiplier = MatchIncome.MultiplierFor(Contract.gradeMultipliers, log.Scores.Grade);
                log.Income = MatchIncome.Compute(Contract.baseMatchFee, multiplier);
                Balance += log.Income;
                int previous = Streak;
                Streak = PromotionRule.NextStreak(Streak, log.Scores.Grade, Contract.promotionMinGrade);
                log.Promoted = PromotionRule.IsEarned(previous, Streak, Contract.promotionMatchesRequired,
                    Contract.nextContract != null);
                MatchDamageGenerator.Apply(_grid, _mask, _a.Damage.ToParams(_a.Stadium),
                    MatchDamageGenerator.MatchSeed((uint)_a.Stadium.initialStateSeed, day));
            }
            Night(day, s);
            log.Balance = Balance;
            Log.Add(log);
            return log;
        }

        private string BuyUpgrades(BalanceToolSet pro)
        {
            var bought = new StringBuilder();
            if (!OwnsMowerPro && Balance >= Price(pro.Mower.price))
            {
                Balance -= Price(pro.Mower.price);
                OwnsMowerPro = true;
                bought.Append("Biçme Pro ");
            }
            if (OwnsMowerPro && !OwnsHosePro && Balance >= Price(pro.Hose.price))
            {
                Balance -= Price(pro.Hose.price);
                OwnsHosePro = true;
                bought.Append("Hortum Pro ");
            }
            if (OwnsMowerPro && OwnsHosePro && !OwnsLinerPro && Balance >= Price(pro.Liner.price))
            {
                Balance -= Price(pro.Liner.price);
                OwnsLinerPro = true;
                bought.Append("Çizgi Pro ");
            }
            var set = new BalanceToolSet
            {
                Name = OwnsMowerPro || OwnsHosePro || OwnsLinerPro
                    ? (OwnsMowerPro && OwnsHosePro && OwnsLinerPro ? "Pro" : "Karışık")
                    : "Taban",
                Mower = OwnsMowerPro ? pro.Mower : _a.Base.Mower,
                Hose = OwnsHosePro ? pro.Hose : _a.Base.Hose,
                Liner = OwnsLinerPro ? pro.Liner : _a.Base.Liner
            };
            SetTools(set);
            return bought.ToString().Trim();
        }

        private static int Price(float price) => Mathf.RoundToInt(price);

        // ------------------------------------------------------------- repair

        public int LastRepairAims;
        public int LastRepairTimeouts;

        public int CountDamaged(int threshold)
        {
            var cells = _grid.Cells;
            int n = 0;
            for (int i = 0; i < cells.Length; i++)
            {
                if (_mask[i] && cells[i].Damage > threshold) n++;
            }
            return n;
        }

        private float Repair(int threshold, float budget)
        {
            LastRepairAims = 0;
            LastRepairTimeouts = 0;
            if (budget <= 0f)
            {
                return 0f;
            }
            var cells = _grid.Cells;
            float seconds = 0f;
            Vector3 last = new Vector3(float.NaN, 0f, 0f);
            float reach = _a.Fork.maxRangeM;

            // Candidate cells (counted damage) with their centres; validated
            // lazily: a candidate cleaned by a neighbouring disc is dropped
            // when it would be picked.
            var candidates = new List<int>();
            var cx = new List<float>();
            var cz = new List<float>();
            int worstStart = -1;
            int worstDamage = threshold;
            for (int i = 0; i < cells.Length; i++)
            {
                if (!_mask[i])
                {
                    continue;
                }
                int d = cells[i].Damage;
                if (d <= threshold)
                {
                    continue;
                }
                Vector3 c = _grid.CellToWorldCenter(i % _grid.Width, i / _grid.Width);
                candidates.Add(i);
                cx.Add(c.x);
                cz.Add(c.z);
                if (d > worstDamage)
                {
                    worstDamage = d;
                    worstStart = i;
                }
            }

            while (seconds < budget && candidates.Count > 0)
            {
                // First spot: the worst one; then the nearest counted cell to
                // where the player stands (a player sweeps an area, not the
                // whole pitch back and forth).
                int worst = -1;
                if (float.IsNaN(last.x))
                {
                    worst = worstStart;
                }
                else
                {
                    while (candidates.Count > 0)
                    {
                        int bestK = 0;
                        float best = float.MaxValue;
                        for (int k = 0; k < candidates.Count; k++)
                        {
                            float dx = cx[k] - last.x;
                            float dz = cz[k] - last.z;
                            float d2 = dx * dx + dz * dz;
                            if (d2 < best)
                            {
                                best = d2;
                                bestK = k;
                            }
                        }
                        int pick = candidates[bestK];
                        if (cells[pick].Damage > threshold)
                        {
                            worst = pick;
                            break;
                        }
                        int lastK = candidates.Count - 1;
                        candidates[bestK] = candidates[lastK];
                        cx[bestK] = cx[lastK];
                        cz[bestK] = cz[lastK];
                        candidates.RemoveAt(lastK);
                        cx.RemoveAt(lastK);
                        cz.RemoveAt(lastK);
                    }
                }
                if (worst < 0)
                {
                    break;
                }
                Vector3 target = SpotCentre(worst, threshold);
                if (!float.IsNaN(last.x))
                {
                    float walk = Mathf.Max(0f, Vector3.Distance(last, target) - reach);
                    seconds += walk / SprintSpeed;
                }
                last = target;
                var origin = new Vector3(target.x, 1.6f, target.z);
                var ctx = new ToolContext(origin, Vector3.forward, new Ray(origin, Vector3.down), _grid, _ => { });
                _grid.TryWorldToCell(target, out int ax, out int ay);
                int aim = _grid.IndexOf(ax, ay);
                int guard = 0;
                while ((cells[aim].Damage > 0 || cells[worst].Damage > threshold) && guard++ < 600 && seconds < budget)
                {
                    _fork.OnUseHeld(ctx, RepairDt);
                    seconds += RepairDt;
                }
                _fork.OnUseReleased(ctx);
                LastRepairAims++;
                if (guard >= 600) LastRepairTimeouts++;
            }
            return Mathf.Min(seconds, budget);
        }

        private Vector3 SpotCentre(int worst, int threshold)
        {
            var cells = _grid.Cells;
            int wx = worst % _grid.Width;
            int wy = worst / _grid.Width;
            double sx = 0, sz = 0, sw = 0;
            for (int y = Mathf.Max(0, wy - 2); y <= Mathf.Min(_grid.Height - 1, wy + 2); y++)
            {
                for (int x = Mathf.Max(0, wx - 2); x <= Mathf.Min(_grid.Width - 1, wx + 2); x++)
                {
                    int i = _grid.IndexOf(x, y);
                    int d = cells[i].Damage;
                    if (!_mask[i] || d <= threshold)
                    {
                        continue;
                    }
                    Vector3 c = _grid.CellToWorldCenter(x, y);
                    sx += c.x * d;
                    sz += c.z * d;
                    sw += d;
                }
            }
            return sw > 0 ? new Vector3((float)(sx / sw), 0f, (float)(sz / sw)) : _grid.CellToWorldCenter(wx, wy);
        }

        // -------------------------------------------------------------- lines

        private List<Vector2[]> _tour;

        /// <summary>
        /// Painting order a player would pick: greedy nearest element end,
        /// elements may be painted in either direction.
        /// </summary>
        private List<Vector2[]> Tour()
        {
            if (_tour != null)
            {
                return _tour;
            }
            var left = new List<Vector2[]>();
            foreach (IdealLine line in _a.Ideal)
            {
                left.Add(line.Polyline);
            }
            _tour = new List<Vector2[]>(left.Count);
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
                Vector2[] chosen = left[best];
                left.RemoveAt(best);
                if (reverse)
                {
                    chosen = (Vector2[])chosen.Clone();
                    Array.Reverse(chosen);
                }
                _tour.Add(chosen);
                at = chosen[chosen.Length - 1];
            }
            return _tour;
        }

        private static float Length(Vector2[] p)
        {
            float length = 0f;
            for (int k = 0; k < p.Length - 1; k++)
            {
                length += Vector2.Distance(p[k], p[k + 1]);
            }
            return length;
        }

        public float LineLengthM
        {
            get
            {
                float sum = 0f;
                foreach (Vector2[] p in Tour()) sum += Length(p);
                return sum;
            }
        }

        public float LineTransitM
        {
            get
            {
                List<Vector2[]> tour = Tour();
                float sum = 0f;
                for (int e = 1; e < tour.Count; e++)
                {
                    sum += Vector2.Distance(tour[e - 1][tour[e - 1].Length - 1], tour[e][0]);
                }
                return sum;
            }
        }

        public float FullLineSeconds(BalanceToolSet tools) =>
            LineLengthM / tools.LineSpeed + LineTransitM / SprintSpeed;

        private float LinesIfNeeded(in InspectionStandard s, float budget)
        {
            bool painted = _liner.Strokes.Count > 0;
            if (painted)
            {
                InspectionScores morning = PitchInspection.Evaluate(_grid, _mask, _liner.Strokes, _a.Ideal, _a.LineParams, s);
                float line01 = morning.Line.Coverage01 * morning.Line.Smoothness01 * morning.Line.Freshness01;
                if (line01 >= 0.999f)
                {
                    return 0f;
                }
            }
            float full = FullLineSeconds(Tools);
            if (painted && full > budget)
            {
                return 0f; // a partial repaint would drop the old strokes: keep them
            }
            _liner.ClearStrokes();
            float seconds = 0f;
            Vector2 prevEnd = default;
            List<Vector2[]> tour = Tour();
            for (int e = 0; e < tour.Count; e++)
            {
                Vector2[] p = tour[e];
                float cost = Length(p) / Tools.LineSpeed + (e > 0 ? Vector2.Distance(prevEnd, p[0]) / SprintSpeed : 0f);
                if (seconds + cost > budget)
                {
                    break;
                }
                InspectionTestUtil.PaintAlong(_liner, _grid, p, 0.1f);
                seconds += cost;
                prevEnd = p[p.Length - 1];
            }
            return seconds;
        }

        // -------------------------------------------------------------- water

        public float WaterAreaRate(BalanceToolSet tools, float dose)
        {
            float r = tools.Hose.coneRadiusM;
            return dose <= 0f ? float.PositiveInfinity : Mathf.PI * r * r * tools.MaxFlow * tools.Hose.moisturePerLiter / dose;
        }

        private float Water(in InspectionStandard s, float budget)
        {
            if (budget <= 0f)
            {
                return 0f;
            }
            var cells = _grid.Cells;
            float target = s.MoistureMin + WaterTargetMargin;
            float cellArea = _cellSize * _cellSize;
            float seconds = 0f;
            float r = Tools.Hose.coneRadiusM;
            float perDoseUnit = Mathf.PI * r * r * Tools.MaxFlow * Tools.Hose.moisturePerLiter; // m²·moisture / s
            foreach (int[] row in _rows)
            {
                foreach (int i in row)
                {
                    CellState c = cells[i];
                    float endMoisture = c.Moisture - EvaporationPerDay;
                    float dose = target - endMoisture;
                    if (dose <= 0f)
                    {
                        continue;
                    }
                    float cost = cellArea * dose / perDoseUnit;
                    if (seconds + cost > budget)
                    {
                        return seconds;
                    }
                    seconds += cost;
                    c.Moisture = (byte)Mathf.Min(100, Mathf.CeilToInt(c.Moisture + dose));
                    cells[i] = c;
                    _wateredToday[i] = true;
                }
            }
            return seconds;
        }

        // --------------------------------------------------------------- mow

        public float FullMowSeconds(BalanceToolSet tools)
        {
            float seconds = 0f;
            float rowsPerPass = tools.Mower.mowWidthM / _cellSize;
            foreach (int[] row in _rows)
            {
                seconds += (row.Length * _cellSize / tools.MowSpeed + TurnSeconds) / rowsPerPass;
            }
            return seconds;
        }

        public float CutHeightFor(in InspectionStandard s, int untilMatch)
        {
            float[] steps = Tools.Mower.cutHeightStepsMm;
            float inWindow = steps[Mathf.Clamp(Tools.Mower.defaultStepIndex, 0, steps.Length - 1)];
            // Lowest step inside the window (the default 25 mm when it is inside).
            for (int k = 0; k < steps.Length; k++)
            {
                if (steps[k] >= s.IdealHeightMinMm && steps[k] <= s.IdealHeightMaxMm)
                {
                    inWindow = steps[k];
                    break;
                }
            }
            if (!_policy.AdaptiveCut || untilMatch < 2)
            {
                return inWindow;
            }
            // One step below the window still inside the band: grows into the window before the match.
            for (int k = steps.Length - 1; k >= 0; k--)
            {
                if (steps[k] < inWindow && steps[k] >= s.HeightMinMm && steps[k] >= Tools.Mower.scalpingHeightThresholdMm)
                {
                    return steps[k];
                }
            }
            return inWindow;
        }

        private void Mow(in InspectionStandard s, int day, int untilMatch, float budget, ref BalanceDayLog log)
        {
            if (budget <= 0f)
            {
                return;
            }
            var cells = _grid.Cells;
            float cut = CutHeightFor(s, untilMatch);
            ToolDefinitionSO m = Tools.Mower;
            float rowsPerPass = m.mowWidthM / _cellSize;
            float cellArea = _cellSize * _cellSize;

            // Tallest rows first; a row whose mean is already at the cut is skipped.
            var order = new List<(float mean, int row)>(_rows.Length);
            for (int r = 0; r < _rows.Length; r++)
            {
                double sum = 0;
                foreach (int i in _rows[r]) sum += cells[i].GrassHeightMm;
                float mean = (float)(sum / _rows[r].Length);
                if (mean > cut + 0.5f)
                {
                    order.Add((mean, r));
                }
            }
            order.Sort((x, y) => y.mean != x.mean ? y.mean.CompareTo(x.mean) : x.row.CompareTo(y.row));

            var p = new MowCutParams
            {
                CutHeightMm = cut,
                MoveDir = Vector2.right,
                ScalpingHeightThresholdMm = m.scalpingHeightThresholdMm,
                ScalpingCutThresholdMm = m.scalpingCutThresholdMm,
                ScalpingHealthDamage = (byte)m.scalpingHealthDamage
            };
            float spent = 0f;
            foreach ((float _, int r) in order)
            {
                int[] row = _rows[r];
                float rowTime = (row.Length * _cellSize / m.MowSpeedOf() + TurnSeconds) / rowsPerPass;
                if (spent + rowTime > budget)
                {
                    break;
                }
                spent += rowTime;
                log.MowSeconds += rowTime;
                double liters = 0;
                foreach (int i in row)
                {
                    MowCutResult res = MowSweep.ApplyCut(cells[i], p);
                    if (res.CutMm > 0f)
                    {
                        cells[i] = res.Cell;
                        liters += res.CutMm * cellArea * m.clippingsLPerM2PerMm;
                        if (cut >= s.IdealHeightMinMm - 5f)
                        {
                            _mowedDay[i] = day;
                        }
                    }
                }
                _clippingsL += liters;
                _basketLevel += (float)liters;
                while (_basketLevel >= m.basketCapacityL)
                {
                    _basketLevel -= m.basketCapacityL;
                    log.BasketFills++;
                    log.BasketSeconds += m.basketEmptySeconds;
                    spent += m.basketEmptySeconds;
                }
            }
        }

        // ------------------------------------------------------------ day end

        private void Evaporate()
        {
            var cells = _grid.Cells;
            for (int i = 0; i < cells.Length; i++)
            {
                CellState c = cells[i];
                c.Moisture = (byte)Mathf.Max(0, c.Moisture - Mathf.RoundToInt(EvaporationPerDay));
                cells[i] = c;
            }
        }

        private void Night(int day, in InspectionStandard s)
        {
            var cells = _grid.Cells;
            var before = new float[cells.Length];
            var regrowing = new bool[cells.Length];
            for (int i = 0; i < cells.Length; i++)
            {
                before[i] = cells[i].GrassHeightMm;
                regrowing[i] = cells[i].RegrowthNights > 0;
            }
            DayEndParams growth = _a.Growth.ToParams();
            growth.PaintFadePerDay = _a.Growth.paintFadePerDay * Mathf.Clamp01(Tools.Liner.paintFadeMultiplier);
            NightPipeline.Run(cells, _grid.Width, _grid.Height, _a.Growth.ToErosionParams(), growth,
                (uint)_a.Stadium.initialStateSeed, day);
            for (int i = 0; i < cells.Length; i++)
            {
                if (!_mask[i] || regrowing[i] || before[i] >= growth.MaxGrassHeightMm - 0.5f)
                {
                    continue;
                }
                float delta = cells[i].GrassHeightMm - before[i];
                if (_wateredToday[i])
                {
                    _growthWateredSum += delta;
                    _growthWateredCount++;
                }
                else
                {
                    _growthDrySum += delta;
                    _growthDryCount++;
                }
                if (_mowedDay[i] >= 0 && cells[i].GrassHeightMm > s.IdealHeightMaxMm)
                {
                    _dwellNightsSum += day - _mowedDay[i] + 1;
                    _dwellCount++;
                    _mowedDay[i] = -1;
                }
            }
        }
    }

    internal static class BalanceExtensions
    {
        public static float MowSpeedOf(this ToolDefinitionSO m) =>
            BalanceSim.WalkSpeed * (m.moveSpeedMultiplier > 0f ? m.moveSpeedMultiplier : 1f);
    }
}
