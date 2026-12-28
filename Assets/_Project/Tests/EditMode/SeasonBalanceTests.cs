using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using Greenkeeper.Core;
using Greenkeeper.Gameplay;
using NUnit.Framework;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace Greenkeeper.Tests
{
    /// <summary>
    /// M.8.5a balance targets, played by <see cref="BalanceSim"/> on the real
    /// assets. The [Explicit] report test runs the full policy search and prints
    /// the Markdown tables copied into Docs/BALANCE.md; the default tests replay
    /// the policies that search found and assert the targets.
    /// </summary>
    public class SeasonBalanceTests
    {
        private static readonly float[] Uses = { 0.6f, 0.7f, 0.8f, 0.9f, 1f };
        private static readonly float[] Waters = { 0f, 0.25f, 0.5f };
        private const int LeagueMatches = 5; // days 2, 5, 8, 11, 14 → equilibrium = matches 3–5

        private BalanceAssets _a;

        [OneTimeSetUp]
        public void Load() => _a = BalanceAssets.Load();

        [OneTimeTearDown]
        public void Unload() => _a?.Dispose();

        // ------------------------------------------------------------ runners

        internal sealed class LeagueRun
        {
            public BalancePolicy Policy;
            public readonly List<BalanceDayLog> Matches = new List<BalanceDayLog>();
            public readonly List<BalanceDayLog> Days = new List<BalanceDayLog>();
            public float DwellNights, GrowthWatered, GrowthDry;
            public float MowSeconds;
            public int Fills;

            public float EquilibriumScore
            {
                get
                {
                    float sum = 0f;
                    int n = 0;
                    for (int k = 2; k < Matches.Count; k++)
                    {
                        sum += Matches[k].Scores.Total;
                        n++;
                    }
                    return n > 0 ? sum / n : 0f;
                }
            }

            public float RepairPerMatch
            {
                get
                {
                    float sum = 0f;
                    foreach (BalanceDayLog d in Days) sum += d.RepairSeconds;
                    int matches = Mathf.Max(1, Matches.Count - 1); // the last match is not repaired inside the run
                    return sum / matches;
                }
            }
        }

        private LeagueRun RunLeague(ContractSO contract, BalanceToolSet tools, BalancePolicy policy, int matches = LeagueMatches)
        {
            var run = new LeagueRun { Policy = policy };
            using (var sim = new BalanceSim(_a, policy, contract, tools))
            {
                int lastDay = MatchCalendar.FirstMatchDay(sim.Info) + (matches - 1) * sim.Info.MatchIntervalDays;
                for (int day = 1; day <= lastDay; day++)
                {
                    BalanceDayLog log = sim.RunDay(day);
                    run.Days.Add(log);
                    run.MowSeconds += log.MowSeconds;
                    run.Fills += log.BasketFills;
                    if (log.IsMatch)
                    {
                        run.Matches.Add(log);
                    }
                }
                run.DwellNights = sim.AverageDwellNights;
                run.GrowthWatered = sim.AverageGrowthWatered;
                run.GrowthDry = sim.AverageGrowthDry;
            }
            return run;
        }

        private LeagueRun BestLeague(ContractSO contract, BalanceToolSet tools, float use)
        {
            LeagueRun best = null;
            foreach (float water in Waters)
            {
                foreach (bool wear in new[] { false, true })
                {
                    foreach (bool adaptive in contract.Tier >= 2 ? new[] { false, true } : new[] { false })
                    {
                        var p = new BalancePolicy { UseFraction = use, WaterShare = water, CleanWear = wear, AdaptiveCut = adaptive };
                        LeagueRun run = RunLeague(contract, tools, p);
                        if (best == null || run.EquilibriumScore > best.EquilibriumScore + 1e-3f)
                        {
                            best = run;
                        }
                    }
                }
            }
            return best;
        }

        internal sealed class SeasonRun
        {
            public BalancePolicy Policy;
            public readonly List<BalanceDayLog> Days = new List<BalanceDayLog>();
            public int PromotionDay = -1;
            public int LastDay;
            public float MowSeconds;
            public int Fills;
            public double ClippingsL;

            public float WorkMinutes
            {
                get
                {
                    float s = 0f;
                    foreach (BalanceDayLog d in Days) s += d.Used + BalanceSim.UiSecondsPerDay;
                    return s / 60f;
                }
            }

            public float DuskMinutes => Days.Count * (BalanceSim.DayLengthSeconds + BalanceSim.UiSecondsPerDay) / 60f;
        }

        /// <summary>T1 with base tools → promotion → T2, buying upgrades when affordable; ends on T2's 3rd match.</summary>
        private SeasonRun RunSeason(BalancePolicy policy)
        {
            policy.BuyUpgrades = true;
            var run = new SeasonRun { Policy = policy };
            using (var sim = new BalanceSim(_a, policy, _a.Contract1, _a.Base))
            {
                int tier2Matches = 0;
                for (int day = 1; day <= 40; day++)
                {
                    BalanceDayLog log = sim.RunDay(day, _a.Pro);
                    run.Days.Add(log);
                    run.MowSeconds += log.MowSeconds;
                    run.Fills += log.BasketFills;
                    if (log.IsMatch && log.Tier >= 2)
                    {
                        tier2Matches++;
                    }
                    if (log.Promoted)
                    {
                        run.PromotionDay = day;
                        sim.AcceptContract(_a.Contract1.nextContract, day + 1);
                    }
                    if (tier2Matches >= 3)
                    {
                        break;
                    }
                }
                run.LastDay = run.Days[run.Days.Count - 1].Day;
                run.ClippingsL = sim.ClippingsLiters;
            }
            return run;
        }

        private SeasonRun BestSeason(float use)
        {
            SeasonRun best = null;
            float bestScore = float.MinValue;
            foreach (float water in Waters)
            {
                foreach (bool wear in new[] { false, true })
                {
                    var p = new BalancePolicy { UseFraction = use, WaterShare = water, CleanWear = wear, AdaptiveCut = true };
                    SeasonRun run = RunSeason(p);
                    float score = 0f;
                    foreach (BalanceDayLog d in run.Days) if (d.IsMatch) score += d.Scores.Total;
                    score -= run.Days.Count * 10f; // shorter seasons (earlier promotion) win
                    if (score > bestScore)
                    {
                        bestScore = score;
                        best = run;
                    }
                }
            }
            return best;
        }

        // ------------------------------------------------------------ formatting

        private static string Grade(InspectionGrade g) => InspectionGradeText.ToLabel(g);

        private static string Grade(float total, InspectionStandard s) => Grade(PitchInspection.GradeFor(total, s));

        private static string MatchCell(BalanceDayLog m)
        {
            InspectionScores s = m.Scores;
            return $"{s.Total:0.0} {Grade(s.Grade)}";
        }

        private static void Emit(StringBuilder sb)
        {
            string text = sb.ToString();
            TestContext.WriteLine(text);
            Debug.Log(text);
        }

        // ------------------------------------------------------------ report

        [Test, Explicit("Calibration report: full policy search (several minutes). Tables → Docs/BALANCE.md.")]
        public void BalanceReport_FullSearch()
        {
            var watch = Stopwatch.StartNew();
            var sb = new StringBuilder();

            // 1) Season flow at 75 % use.
            SeasonRun season = BestSeason(0.75f);
            sb.AppendLine("### Sezon akışı (kullanım %75, en iyi politika: " + season.Policy + ")");
            sb.AppendLine();
            sb.AppendLine("| Gün | Kademe | Alet | Onarım s | Çizgi s | Sulama s | Biçme s | Sepet | Bant pay | Pencere pay | Nem pay | Boy | Çizgi | Nem | Hasar | Toplam | Not | Gelir | Bakiye | Alınan |");
            sb.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|");
            foreach (BalanceDayLog d in season.Days)
            {
                InspectionScores s = d.Scores;
                string match = d.IsMatch
                    ? $"{s.Height.Band01:0.00} | {s.Height.IdealShare01:0.00} | {s.MoistureInRange01:0.00} | {s.GrassHeight:0.0} | {s.Lines:0.0} | {s.Moisture:0.0} | {s.Damage:0.0} | **{s.Total:0.0}** | **{Grade(s.Grade)}** | {d.Income} "
                    : "– | – | – | – | – | – | – | – | – | – ";
                sb.AppendLine($"| {d.Day}{(d.IsMatch ? " ⚽" : "")}{(d.Promoted ? " ⬆" : "")} | K{d.Tier} | {d.Tools} | {d.RepairSeconds:0} | {d.LineSeconds:0} | {d.WaterSeconds:0} | {d.MowSeconds:0} | {d.BasketFills} | {match}| {d.Balance} | {d.Bought} |");
            }
            sb.AppendLine();
            sb.AppendLine($"Sezon: {season.LastDay} gün, terfi {season.PromotionDay}. gün sonunda. İş süresiyle {season.WorkMinutes:0} dk (oyuncu işi bitince K'ya basar), her gün akşama kadar sürerse {season.DuskMinutes:0} dk.");
            Emit(sb);
            sb.Clear();

            // 2) Equilibrium tables.
            var configs = new (string name, ContractSO contract, BalanceToolSet tools)[]
            {
                ("K1 · Taban", _a.Contract1, _a.Base),
                ("K2 · Taban", _a.Contract2, _a.Base),
                ("K2 · Pro", _a.Contract2, _a.Pro),
                ("K2 · Elite (bellek içi)", _a.Contract2, _a.Elite)
            };
            var bestRuns = new Dictionary<string, LeagueRun>();
            foreach (var cfg in configs)
            {
                InspectionStandard std = cfg.contract.league.ToStandard();
                sb.AppendLine($"### Denge · {cfg.name} (maçlar 2/5/8/11/14; denge = maç 3–5 ortalaması)");
                sb.AppendLine();
                sb.AppendLine("| Kullanım | Politika | Maç 1 | Maç 2 | Maç 3 | Maç 4 | Maç 5 | Denge | Pencere pay (maç 5) | Bant pay | Nem pay | Onarım s/maç |");
                sb.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|---|");
                foreach (float use in Uses)
                {
                    LeagueRun run = BestLeague(cfg.contract, cfg.tools, use);
                    bestRuns[$"{cfg.name}@{Mathf.RoundToInt(use * 100f)}"] = run;
                    var cells = new StringBuilder();
                    foreach (BalanceDayLog m in run.Matches) cells.Append(MatchCell(m)).Append(" | ");
                    InspectionScores last = run.Matches[run.Matches.Count - 1].Scores;
                    sb.AppendLine($"| %{use * 100f:0} | {run.Policy.WaterShare * 100f:0}% su{(run.Policy.CleanWear ? ", aşınma" : "")}{(run.Policy.AdaptiveCut ? ", uyarlamalı" : "")} | {cells}**{run.EquilibriumScore:0.0} {Grade(run.EquilibriumScore, std)}** | {last.Height.IdealShare01:0.00} | {last.Height.Band01:0.00} | {last.MoistureInRange01:0.00} | {run.RepairPerMatch:0} |");
                }
                sb.AppendLine();
                Emit(sb);
                sb.Clear();
            }

            // 3) Metrics.
            sb.AppendLine("### Metrikler");
            sb.AppendLine();
            float basket = season.Fills > 0 ? season.MowSeconds / season.Fills : 0f;
            sb.AppendLine($"- Sepet: sezon boyu {season.Fills} dolum, biçme süresi {season.MowSeconds:0} s → ortalama **{basket:0} s** / dolum (hedef ~90).");
            LeagueRun k1 = bestRuns["K1 · Taban@80"];
            LeagueRun k2 = bestRuns["K2 · Pro@80"];
            sb.AppendLine($"- Gece büyümesi (K1 taban %80): sulanan **{k1.GrowthWatered:0.00} mm**, sulanmayan **{k1.GrowthDry:0.00} mm** (sağlık 70, nem çarpanı dahil).");
            sb.AppendLine($"- Pencerede kalma: K1 25–35 **{k1.DwellNights:0.0} gece**, K2 {_a.Contract2.league.idealHeightMinMm:0}–{_a.Contract2.league.idealHeightMaxMm:0} **{k2.DwellNights:0.0} gece**.");
            using (var probe = new BalanceSim(_a, default, _a.Contract1, _a.Base))
            {
                sb.AppendLine($"- Çizgi: {probe.LineLengthM:0} m boya + {probe.LineTransitM:0} m geçiş.");
                sb.AppendLine();
                sb.AppendLine("| Kademe · Alet | Tam biçme s | Tam sulama s | Çizgi s | Onarım s/maç | Döngü işi s | Döngü bütçesi s | Oran |");
                sb.AppendLine("|---|---|---|---|---|---|---|---|");
                foreach (var cfg in configs)
                {
                    InspectionStandard std = cfg.contract.league.ToStandard();
                    float mow = probe.FullMowSeconds(cfg.tools);
                    float dose = std.MoistureMin + BalanceSim.WaterTargetMargin + BalanceSim.EvaporationPerDay - SteadyMorningMoisture();
                    float water = probe.PitchCellCount * 0.25f / probe.WaterAreaRate(cfg.tools, dose);
                    float lines = probe.FullLineSeconds(cfg.tools);
                    float repair = bestRuns[$"{cfg.name}@80"].RepairPerMatch;
                    float work = mow + water + lines + repair;
                    float budget = 3f * BalanceSim.DayLengthSeconds;
                    sb.AppendLine($"| {cfg.name} | {mow:0} | {water:0} | {lines:0} | {repair:0} | {work:0} | {budget:0} | **{work / budget:0.00}** |");
                }
            }
            sb.AppendLine();
            sb.AppendLine($"_Düzenek süresi {watch.Elapsed.TotalSeconds:0} s._");
            Emit(sb);
        }

        // ------------------------------------------------------------ targets (default suite)

        /// <summary>Small policy search for the default suite: water {0, 30, 60 %} × clean wear; K2 cuts adaptively.</summary>
        private LeagueRun QuickBest(ContractSO contract, BalanceToolSet tools, float use, int matches = LeagueMatches)
        {
            LeagueRun best = null;
            foreach (float water in new[] { 0f, 0.3f, 0.6f })
            {
                foreach (bool wear in new[] { false, true })
                {
                    var p = new BalancePolicy { UseFraction = use, WaterShare = water, CleanWear = wear, AdaptiveCut = contract.Tier >= 2 };
                    LeagueRun run = RunLeague(contract, tools, p, matches);
                    float score = matches >= 3 ? run.EquilibriumScore : run.Matches[matches - 1].Scores.Total;
                    float bestScore = best == null ? float.MinValue
                        : (matches >= 3 ? best.EquilibriumScore : best.Matches[matches - 1].Scores.Total);
                    if (score > bestScore + 1e-3f)
                    {
                        best = run;
                    }
                }
            }
            return best;
        }

        private static InspectionGrade GradeOf(float total, ContractSO c) => PitchInspection.GradeFor(total, c.league.ToStandard());

        private static void Log(string line)
        {
            TestContext.WriteLine(line);
            Debug.Log("[M.8.5a balance] " + line);
        }

        [Test, Ignore("M.10d: re-derived with the weather/equipment harness")]
        public void K1_FirstMatch_BaseTools_IsAtLeastB()
        {
            // Target: T1 match 1 (day 2) with base tools and efficient play ≥ B.
            LeagueRun run = QuickBest(_a.Contract1, _a.Base, 0.75f, 1);
            BalanceDayLog m = run.Matches[0];
            Log($"K1 match 1 @75 %: {m.Scores.Total:0.0} {m.Scores.Grade} ({run.Policy})");
            Assert.That(m.Day, Is.EqualTo(2), "first match on day 2 (firstMatchOffsetDays 1)");
            Assert.That(m.Scores.Grade, Is.LessThanOrEqualTo(InspectionGrade.B));
        }

        [Test, Ignore("M.10d: re-derived with the weather/equipment harness")]
        public void K1_Equilibrium_A_NeedsSeventyToEightyPercentOfTheDay()
        {
            // Target: later T1 matches reach A with ~70–80 % of the day, not with much less.
            LeagueRun at80 = QuickBest(_a.Contract1, _a.Base, 0.8f);
            LeagueRun at60 = QuickBest(_a.Contract1, _a.Base, 0.6f);
            Log($"K1 base equilibrium: 80 % {at80.EquilibriumScore:0.0}, 60 % {at60.EquilibriumScore:0.0}");
            Assert.That(GradeOf(at80.EquilibriumScore, _a.Contract1), Is.LessThanOrEqualTo(InspectionGrade.A), "A at 80 %");
            Assert.That(GradeOf(at60.EquilibriumScore, _a.Contract1), Is.GreaterThan(InspectionGrade.A), "not A at 60 %");
        }

        [Test, Ignore("M.10d: re-derived with the weather/equipment harness")]
        public void K2_Equilibrium_BaseCToB_ProA_EliteHigher()
        {
            // Target: T2 is C–B with base tools, A with Pro; Elite makes the top grades easier.
            float baseScore = QuickBest(_a.Contract2, _a.Base, 0.8f).EquilibriumScore;
            float pro = QuickBest(_a.Contract2, _a.Pro, 0.8f).EquilibriumScore;
            float elite = QuickBest(_a.Contract2, _a.Elite, 0.8f).EquilibriumScore;
            Log($"K2 equilibrium @80 %: base {baseScore:0.0}, Pro {pro:0.0}, Elite {elite:0.0}");
            Assert.That(GradeOf(baseScore, _a.Contract2), Is.InRange(InspectionGrade.B, InspectionGrade.C), "base C–B");
            Assert.That(GradeOf(pro, _a.Contract2), Is.LessThanOrEqualTo(InspectionGrade.A), "Pro A");
            Assert.That(elite, Is.GreaterThan(pro + 2f), "Elite clearly above Pro");
        }

        [Test]
        public void EverythingOnTheWholePitch_NeverFitsACycle()
        {
            // Target: doing every job on the whole pitch never fits a match cycle (repair not even counted).
            using (var probe = new BalanceSim(_a, default, _a.Contract1, _a.Base))
            {
                foreach (ContractSO c in new[] { _a.Contract1, _a.Contract2 })
                {
                    InspectionStandard std = c.league.ToStandard();
                    float dose = std.MoistureMin + BalanceSim.WaterTargetMargin + BalanceSim.EvaporationPerDay - SteadyMorningMoisture();
                    foreach (BalanceToolSet t in new[] { _a.Base, _a.Pro, _a.Elite })
                    {
                        float work = probe.FullMowSeconds(t) + probe.PitchCellCount * 0.25f / probe.WaterAreaRate(t, dose)
                            + probe.FullLineSeconds(t);
                        float ratio = work / (3f * BalanceSim.DayLengthSeconds);
                        Log($"everything K{c.Tier} {t.Name}: {work:0} s / {3f * BalanceSim.DayLengthSeconds:0} s = {ratio:0.00}");
                        Assert.That(ratio, Is.GreaterThan(1f), $"K{c.Tier} {t.Name}");
                    }
                }
            }
        }

        [Test, Ignore("M.10d: re-derived with the weather/equipment harness")]
        public void Season_Length_Basket_AndPromotion()
        {
            // Targets: season ~60–90 min of play, basket fills ~every 90 s, T1 promotion after 2 matches.
            var p = new BalancePolicy { UseFraction = 0.75f, WaterShare = 0.3f, CleanWear = true, AdaptiveCut = true };
            SeasonRun season = RunSeason(p);
            float basket = season.MowSeconds / Mathf.Max(1, season.Fills);
            Log($"season: {season.LastDay} days, promotion day {season.PromotionDay}, {season.WorkMinutes:0} min work-based ({season.DuskMinutes:0} to dusk), basket {basket:0} s");
            Assert.That(season.PromotionDay, Is.EqualTo(5), "two B+ matches on days 2 and 5");
            Assert.That(season.LastDay, Is.EqualTo(13));
            Assert.That(season.WorkMinutes, Is.InRange(60f, 90f));
            Assert.That(basket, Is.InRange(75f, 105f));
        }

        [Test]
        public void Simulation_IsDeterministic()
        {
            var p = new BalancePolicy { UseFraction = 0.8f, WaterShare = 0.3f, CleanWear = true };
            LeagueRun a = RunLeague(_a.Contract1, _a.Base, p, 3);
            LeagueRun b = RunLeague(_a.Contract1, _a.Base, p, 3);
            for (int k = 0; k < a.Matches.Count; k++)
            {
                Assert.That(b.Matches[k].Scores.Total, Is.EqualTo(a.Matches[k].Scores.Total), $"match {k + 1}");
                Assert.That(b.Matches[k].Used, Is.EqualTo(a.Matches[k].Used), $"match {k + 1} time");
            }
        }

        // ------------------------------------------------------------ probe

        /// <summary>
        /// Calibration probe: a few in-memory value variants on the target
        /// points only (K1 base 70/80 %, K2 base/Pro/Elite 80 %), small policy
        /// search. Used to pick the asset values; nothing is written to disk.
        /// </summary>
        [Test, Explicit("Calibration probe (minutes). Edit the variants, run, copy the table.")]
        public void BalanceProbe_Variants()
        {
            var watch = Stopwatch.StartNew();
            var variants = new (string name, System.Action<BalanceAssets> apply)[]
            {
                ("P1 K1 diz kredisi 0,80 · K2 diz 0,40/0,80, tam 0,85", a =>
                {
                    a.Contract1.league.areaKneeCredit = 0.8f;
                    a.Contract2.league.areaKneeShare = 0.4f; a.Contract2.league.areaKneeCredit = 0.8f; a.Contract2.league.areaFullShare = 0.85f;
                }),
                ("P2 K1 0,80 · K2 diz 0,38/0,82, tam 0,85", a =>
                {
                    a.Contract1.league.areaKneeCredit = 0.8f;
                    a.Contract2.league.areaKneeShare = 0.38f; a.Contract2.league.areaKneeCredit = 0.82f; a.Contract2.league.areaFullShare = 0.85f;
                }),
                ("P3 K1 0,80 · K2 diz 0,40/0,85, tam 0,85", a =>
                {
                    a.Contract1.league.areaKneeCredit = 0.8f;
                    a.Contract2.league.areaKneeShare = 0.4f; a.Contract2.league.areaKneeCredit = 0.85f; a.Contract2.league.areaFullShare = 0.85f;
                }),
            };
            var sb = new StringBuilder();
            sb.AppendLine("### Probe");
            sb.AppendLine();
            sb.AppendLine("| Varyant | Nokta | Politika | Maç 1 | Denge | Pencere pay | Bant pay | Nem pay | Onarım s/maç | Pencerede gece | Büyüme sulanan/kuru |");
            sb.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|");
            foreach (var v in variants)
            {
                _a.Dispose();
                _a = BalanceAssets.Load();
                _a.MakeTunable();
                v.apply(_a);
                var points = new (string name, ContractSO c, BalanceToolSet t, float use)[]
                {
                    ("K1 Taban %60", _a.Contract1, _a.Base, 0.6f),
                    ("K1 Taban %70", _a.Contract1, _a.Base, 0.7f),
                    ("K1 Taban %80", _a.Contract1, _a.Base, 0.8f),
                    ("K2 Taban %80", _a.Contract2, _a.Base, 0.8f),
                    ("K2 Pro %80", _a.Contract2, _a.Pro, 0.8f),
                    ("K2 Elite %80", _a.Contract2, _a.Elite, 0.8f),
                    ("K2 Pro %100", _a.Contract2, _a.Pro, 1f),
                    ("K2 Elite %100", _a.Contract2, _a.Elite, 1f),
                };
                foreach (var pt in points)
                {
                    LeagueRun best = null;
                    foreach (float water in new[] { 0f, 0.3f, 0.6f })
                    {
                        foreach (bool wear in new[] { false, true })
                        {
                            var p = new BalancePolicy { UseFraction = pt.use, WaterShare = water, CleanWear = wear, AdaptiveCut = pt.c.Tier >= 2 };
                            LeagueRun run = RunLeague(pt.c, pt.t, p);
                            if (best == null || run.EquilibriumScore > best.EquilibriumScore + 1e-3f)
                            {
                                best = run;
                            }
                        }
                    }
                    InspectionStandard std = pt.c.league.ToStandard();
                    InspectionScores last = best.Matches[best.Matches.Count - 1].Scores;
                    sb.AppendLine($"| {v.name} | {pt.name} | {best.Policy.WaterShare * 100f:0}% su{(best.Policy.CleanWear ? ", aşınma" : "")} | {MatchCell(best.Matches[0])} | **{best.EquilibriumScore:0.0} {Grade(best.EquilibriumScore, std)}** | {last.Height.IdealShare01:0.00} | {last.Height.Band01:0.00} | {last.MoistureInRange01:0.00} | {best.RepairPerMatch:0} | {best.DwellNights:0.0} | {best.GrowthWatered:0.00}/{best.GrowthDry:0.00} |");
                }
                Debug.Log($"[probe] {v.name} done at {watch.Elapsed.TotalSeconds:0} s");
            }
            sb.AppendLine();
            sb.AppendLine($"_Probe süresi {watch.Elapsed.TotalSeconds:0} s._");
            Emit(sb);
        }

        /// <summary>Unwatered steady state at dawn: m = (1−lerp)(m − evap) + lerp·target.</summary>
        private float SteadyMorningMoisture()
        {
            float lerp = _a.Growth.overnightMoistureLerp;
            return (lerp * _a.Growth.overnightMoistureTarget - (1f - lerp) * BalanceSim.EvaporationPerDay) / lerp;
        }
    }
}
