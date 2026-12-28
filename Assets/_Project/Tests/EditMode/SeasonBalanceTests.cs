using System;
using System.Collections.Generic;
using Stopwatch = System.Diagnostics.Stopwatch;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Greenkeeper.Core;
using Greenkeeper.EditorTools;
using Greenkeeper.Gameplay;
using NUnit.Framework;
using UnityEngine;

namespace Greenkeeper.Tests
{
    /// <summary>
    /// Season targets of M.10d (Docs/BALANCE.md), played by
    /// <see cref="SeasonSim"/> with three player profiles over many weather
    /// seeds. The default tests use few seeds and leave some slack; the
    /// [Explicit] report plays 200 per profile and writes the tables.
    /// </summary>
    public class SeasonBalanceTests
    {
        private const string ProbeFile = "Temp/balance_probe.txt";
        private const string ReportFile = "Temp/balance_report.md";

        private BalanceAssets _a;

        [OneTimeSetUp]
        public void Load() => _a = BalanceAssets.Load();

        [OneTimeTearDown]
        public void Unload() => _a?.Dispose();

        private static SeasonRun[] Play(BalanceAssets a, PlayerProfile p, int seeds, bool weather = true, bool neverWaters = false)
        {
            var runs = new SeasonRun[seeds];
            // The assets are only read here and every season has its own grid.
            var options = new ParallelOptions { MaxDegreeOfParallelism = Mathf.Clamp(Environment.ProcessorCount - 4, 1, 8) };
            Parallel.For(0, seeds, options, k =>
            {
                using (var sim = new SeasonSim(a, p, (uint)(k + 1), weather) { NeverWaters = neverWaters })
                {
                    runs[k] = sim.Play();
                }
            });
            return runs;
        }

        private static float PromotedBy(SeasonRun[] runs, int day) =>
            runs.Count(r => r.PromotionDay > 0 && r.PromotionDay <= day) / (float)runs.Length;

        // ------------------------------------------------------------ targets

        [Test]
        public void GoodPlayer_BadLuckNeverCostsThePromotion_AndDrivesTheStadiumMower()
        {
            SeasonRun[] runs = Play(_a, PlayerProfile.Good(), 32);
            TestContext.WriteLine(Summary("İyi", runs));
            Assert.That(PromotedBy(runs, 5), Is.GreaterThanOrEqualTo(0.9f), "promoted on day 5");
            Assert.That(PromotedBy(runs, 8), Is.EqualTo(1f), "everyone by day 8");
            Assert.That(runs.Count(r => r.StadiumMowerDays >= 2) / 32f, Is.GreaterThanOrEqualTo(0.9f), "stadium mower for two days or more");
        }

        [Test]
        public void AverageAndNovice_GetThere_WithSomethingToBuyEveryDay()
        {
            SeasonRun[] average = Play(_a, PlayerProfile.Average(), 24);
            SeasonRun[] novice = Play(_a, PlayerProfile.Novice(), 24);
            TestContext.WriteLine(Summary("Ortalama", average));
            TestContext.WriteLine(Summary("Acemi", novice));
            Assert.That(PromotedBy(average, 8), Is.GreaterThanOrEqualTo(0.85f), "average by day 8");
            Assert.That(PromotedBy(novice, 14), Is.GreaterThanOrEqualTo(0.85f), "novice by day 14");
            foreach (SeasonRun r in average.Concat(novice))
            {
                Assert.That(r.Days.All(d => d.HasGoal), Is.True, $"seed {r.Seed}: a day without a goal in the shop");
            }
        }

        /// <summary>The first match after the promotion may be a shock; from the second on a novice mostly gets a C.</summary>
        [Test]
        public void Novice_DoesNotGetStuckInTheSecondTier()
        {
            SeasonRun[] novice = Play(_a, PlayerProfile.Novice(), 40);
            TestContext.WriteLine(TierTwoGrades("Acemi", novice));
            for (int k = 1; k <= 2; k++)
            {
                InspectionScores[] m = TierTwoMatch(novice, k);
                Assert.That(m.Length, Is.GreaterThan(20), $"second-tier match {k + 1} is played");
                InspectionGrade usual = m.GroupBy(x => x.Grade).OrderByDescending(g => g.Count()).First().Key;
                Assert.That(usual, Is.EqualTo(InspectionGrade.C), $"second-tier match {k + 1}");
            }
        }

        [Test]
        public void Work_DoesNotFitAtFirst_AndFitsWithTheFullSet()
        {
            // M.10d replaces the M.8.5 rule "the work never fits" (approved by Poyraz).
            float first = SeasonSim.WorkRatio(_a, false, out string a);
            float full = SeasonSim.WorkRatio(_a, true, out string b);
            TestContext.WriteLine(a + "\n" + b);
            Assert.That(first, Is.GreaterThanOrEqualTo(1.8f), "first tools");
            Assert.That(full, Is.LessThanOrEqualTo(1f), "full second tier set");
        }

        [Test]
        public void NoWatering_InDryWeather_CannotGetAnAOnMoisture()
        {
            SeasonRun[] runs = Play(_a, PlayerProfile.Good(), 24, neverWaters: true);
            float gradeA = _a.League1.gradeA;
            bool Dry(BalanceDayLog d) => d.Plan.Weather == WeatherKind.Clear || d.Plan.Weather == WeatherKind.Hot;
            var dry = new List<double>();
            foreach (SeasonRun r in runs)
            {
                foreach (BalanceDayLog d in r.Days)
                {
                    // A dry spell: match day and the day before without rain or cloud.
                    if (d.IsMatch && d.Tier == 1 && Dry(d) && Dry(r.Days[d.Day - 2]))
                    {
                        dry.Add(d.Scores.Moisture);
                        Assert.That(d.Scores.Moisture, Is.LessThan(gradeA), $"seed {r.Seed} day {d.Day}");
                    }
                }
            }
            TestContext.WriteLine($"{dry.Count} dry match days without water: median {Median(dry):0}, best {dry.Max():0}");
            Assert.That(dry.Count, Is.GreaterThan(5));
        }

        [Test]
        public void Simulation_IsDeterministic()
        {
            SeasonRun a = Play(_a, PlayerProfile.Average(), 1)[0];
            SeasonRun b = Play(_a, PlayerProfile.Average(), 1)[0];
            Assert.That(b.Days.Count, Is.EqualTo(a.Days.Count));
            for (int k = 0; k < a.Days.Count; k++)
            {
                Assert.That(b.Days[k].Scores.Total, Is.EqualTo(a.Days[k].Scores.Total), $"day {k + 1}");
                Assert.That(b.Days[k].Balance, Is.EqualTo(a.Days[k].Balance), $"day {k + 1} money");
            }
        }

        // ------------------------------------------------------------ report

        private static string Grade(InspectionGrade g) => InspectionGradeText.ToLabel(g);

        private static double Median(IEnumerable<double> values)
        {
            double[] v = values.OrderBy(x => x).ToArray();
            return v.Length == 0 ? 0 : v.Length % 2 == 1 ? v[v.Length / 2] : 0.5 * (v[v.Length / 2 - 1] + v[v.Length / 2]);
        }

        private static string Summary(string name, SeasonRun[] runs)
        {
            float n = runs.Length;
            string Per(Func<SeasonRun, bool> f) => $"%{100f * runs.Count(f) / n:0}";
            var days = runs.SelectMany(r => r.Days).ToArray();
            double work = days.Sum(d => (double)d.Used);
            return $"{name} | {Per(r => r.PromotionDay == 5)} / {Per(r => r.PromotionDay > 0 && r.PromotionDay <= 8)} / {Per(r => r.PromotionDay > 0 && r.PromotionDay <= 14)}"
                + $" | {runs.Max(r => r.PromotionDay < 0 ? 99 : r.PromotionDay)} | {Median(runs.Select(r => (double)r.LastDay)):0}"
                + $" | {runs.Average(r => r.Offers):0.0} ({runs.Min(r => r.Offers)}–{runs.Max(r => r.Offers)}) | {Per(r => r.StadiumMowerDays >= 2)}"
                + $" | {runs.Average(r => r.Days.Sum(d => d.Income)):0} | {days.Count(d => !d.HasGoal)}"
                + $" | {days.Average(d => d.Refuels):0.00} | %{100.0 * days.Sum(d => (double)d.BasketSeconds + d.FuelSeconds) / work:0.0}";
        }

        /// <summary>Grades of the 1st, 2nd … match after the promotion, best first.</summary>
        private static string TierTwoGrades(string name, SeasonRun[] runs)
        {
            var sb = new StringBuilder($"| {name} |");
            for (int k = 0; k < 3; k++)
            {
                InspectionScores[] m = TierTwoMatch(runs, k);
                sb.Append(m.Length == 0 ? " – |" : $" {Median(m.Select(x => (double)x.Total)):0} · "
                    + string.Join(" ", m.GroupBy(x => x.Grade).OrderBy(g => g.Key).Select(g => $"{Grade(g.Key)} %{100 * g.Count() / m.Length}")) + " |");
            }
            return sb.ToString();
        }

        /// <summary>Scores of every season's k-th match in the second tier.</summary>
        private static InspectionScores[] TierTwoMatch(SeasonRun[] runs, int k) =>
            runs.Select(r => r.Days.Where(d => d.IsMatch && d.Tier == 2).Skip(k).Take(1).ToArray())
                .Where(d => d.Length == 1).Select(d => d[0].Scores).ToArray();

        private const string TierTwoHead = "| Profil | 1. K2 maçı | 2. K2 maçı | 3. K2 maçı |\n|---|---|---|---|";

        private static string TimeSplit(string name, SeasonRun[] runs)
        {
            BalanceDayLog[] d = runs.SelectMany(r => r.Days).ToArray();
            string By(int tier) => string.Join(" · ", new (string n, Func<BalanceDayLog, float> f)[]
            {
                ("biçme", x => x.MowSeconds), ("onarım", x => x.RepairSeconds), ("çizgi", x => x.LineSeconds),
                ("su", x => x.WaterSeconds), ("drenaj", x => x.DrainSeconds), ("sepet+yakıt", x => x.BasketSeconds + x.FuelSeconds)
            }.Select(k => $"{k.n} {d.Where(x => x.Tier == tier).Select(k.f).DefaultIfEmpty(0f).Average():0}"));
            string m = string.Join(" ", runs.SelectMany(r => r.Days.Where(x => x.IsMatch).Select((x, k) => (x, k))).Where(t => t.k < 6)
                .GroupBy(t => t.k).OrderBy(g => g.Key).Select(g => $"[{g.Key + 1}: {g.Average(t => t.x.Scores.Total):0} | {g.Average(t => t.x.Scores.GrassHeight):0}/{g.Average(t => t.x.Scores.Lines):0}/{g.Average(t => t.x.Scores.Moisture):0}/{g.Average(t => t.x.Scores.Damage):0}]"));
            return $"{name}: K1 s/gün {By(1)} — K2 s/gün {By(2)}\n  maçlar {m}\n  alımlar "
                + string.Join(" ", Enumerable.Range(0, 9).Select(k => { var on = runs.Select(r => r.BoughtOn[k]).Where(x => x > 0).ToArray(); return $"{k}:{(on.Length == 0 ? "–" : Median(on.Select(x => (double)x)).ToString("0") + "g%" + 100 * on.Length / runs.Length)}"; }));
        }

        private const string SummaryHead =
            "| Profil | Terfi g5 / ≤g8 / ≤g14 | En geç | Sezon sonu (ortanca gün) | Teklif | Stadyum mak. ≥ 2 gün | Gelir ₺ | Hedefsiz gün | Dolum / gün | Sepet + yakıt payı |\n|---|---|---|---|---|---|---|---|---|---|";

        private static string DayTable(SeasonRun[] runs)
        {
            var sb = new StringBuilder();
            sb.AppendLine("| Gün | Maç | Toplam (ortanca) | En kötü – en iyi | Boy | Çizgi | Nem | Hasar | Biçilen | Akşam bakiyesi ₺ |");
            sb.AppendLine("|---|---|---|---|---|---|---|---|---|---|");
            int last = (int)Median(runs.Select(r => (double)r.LastDay));
            for (int day = 1; day <= last; day++)
            {
                BalanceDayLog[] d = runs.Where(r => r.Days.Count >= day).Select(r => r.Days[day - 1]).ToArray();
                BalanceDayLog[] m = d.Where(x => x.IsMatch).ToArray();
                string match = "– | – | – | – | – | – | –";
                if (m.Length > d.Length / 4)
                {
                    double total = Median(m.Select(x => (double)x.Scores.Total));
                    string grades = string.Join(" ", m.GroupBy(x => x.Scores.Grade).OrderBy(g => g.Key)
                        .Select(g => $"{Grade(g.Key)} %{100 * g.Count() / m.Length}"));
                    match = $"K{(m.Average(x => x.Tier) > 1.5 ? 2 : 1)} · {grades} | **{total:0}** | {m.Min(x => x.Scores.Total):0} – {m.Max(x => x.Scores.Total):0}"
                        + $" | {Median(m.Select(x => (double)x.Scores.GrassHeight)):0} | {Median(m.Select(x => (double)x.Scores.Lines)):0}"
                        + $" | {Median(m.Select(x => (double)x.Scores.Moisture)):0} | {Median(m.Select(x => (double)x.Scores.Damage)):0}";
                }
                sb.AppendLine($"| {day} | {match} | %{100 * d.Average(x => x.MowedShare):0} | {Median(d.Select(x => (double)x.Balance)):0} |");
            }
            return sb.ToString();
        }

        private static string OfferTable(BalanceAssets a, IReadOnlyList<(string name, SeasonRun[] runs)> sets)
        {
            var sb = new StringBuilder();
            sb.AppendLine("| Teklif | Fiyat ₺ | " + string.Join(" | ", sets.Select(s => s.name)) + " |");
            sb.AppendLine("|---|---|" + string.Concat(sets.Select(_ => "---|")));
            for (int k = 0; k < ProgressionAssetsBuilder.OfferCount; k++)
            {
                sb.Append($"| {a.Catalog.Get(k).displayName} | {ShopCatalogSO.PriceOf(a.Catalog.Get(k).upgrade)} |");
                foreach (var s in sets)
                {
                    int[] on = s.runs.Select(r => r.BoughtOn[k]).Where(d => d > 0).ToArray();
                    sb.Append(on.Length == 0 ? " – |"
                        : $" gün {Median(on.Select(d => (double)d)):0} ({on.Min()}–{on.Max()}), %{100 * on.Length / s.runs.Length} |");
                }
                sb.AppendLine();
            }
            return sb.ToString();
        }

        /// <summary>The same players without a drop of water: what the job is worth.</summary>
        private static string DryTable(BalanceAssets a, IReadOnlyList<(string Name, SeasonRun[] runs)> sets, int seeds)
        {
            var sb = new StringBuilder();
            foreach (var s in sets)
            {
                SeasonRun[] dry = Play(a, PlayerProfile.All().First(p => p.Name == s.Name), seeds, true, true);
                foreach (var v in new[] { (n: s.Name + ", sular", r: s.runs), (n: s.Name + ", sulamaz", r: dry) })
                {
                    string By(Func<InspectionScores, float> f) => string.Join(" / ", Enumerable.Range(0, 5).Select(k =>
                        Median(v.r.Select(r => r.Days.Where(d => d.IsMatch).ElementAtOrDefault(k)).Where(d => d.IsMatch).Select(d => (double)f(d.Scores))).ToString("0")));
                    sb.AppendLine($"| {v.n} | %{100 * PromotedBy(v.r, 5):0} / %{100 * PromotedBy(v.r, 8):0} / %{100 * PromotedBy(v.r, 14):0} | {By(x => x.Moisture)} | {By(x => x.Total)} |");
                }
            }
            return sb.ToString();
        }

        [Test, Explicit("Report: 3 profiles × 200 seeds, with and without weather. Writes Temp/balance_report.md for Docs/BALANCE.md.")]
        public void BalanceReport()
        {
            var watch = Stopwatch.StartNew();
            var sb = new StringBuilder();
            var sets = PlayerProfile.All().Select(p => (p.Name, runs: Play(_a, p, 200))).ToArray();
            sb.AppendLine(SummaryHead);
            foreach (var s in sets) sb.AppendLine("| " + Summary(s.Name, s.runs) + " |");
            sb.AppendLine().AppendLine(OfferTable(_a, sets));
            foreach (var s in sets) sb.AppendLine($"#### {s.Name}").AppendLine().AppendLine(DayTable(s.runs));

            sb.AppendLine(TierTwoHead);
            foreach (var s in sets) sb.AppendLine(TierTwoGrades(s.Name, s.runs));
            sb.AppendLine();

            sb.AppendLine("| Profil | Ortalama terfi günü, sakin | havalı ve olaylı | Fark (gün) | Geç kalan tohum |").AppendLine("|---|---|---|---|---|");
            foreach (var s in sets)
            {
                SeasonRun[] calm = Play(_a, PlayerProfile.All().First(p => p.Name == s.Name), 200, false);
                double Day(SeasonRun r) => r.PromotionDay < 0 ? SeasonSim.MaxDays : r.PromotionDay;
                int later = Enumerable.Range(0, 200).Count(k => Day(s.runs[k]) > Day(calm[k]));
                sb.AppendLine($"| {s.Name} | {calm.Average(Day):0.00} | {s.runs.Average(Day):0.00} | {s.runs.Average(Day) - calm.Average(Day):+0.00;-0.00} | %{later / 2f:0} |");
            }
            sb.AppendLine().AppendLine("| Hiç sulamazsa | Terfi g5 / ≤g8 / ≤g14 | Nem notu 1. / 2. / 3. / 4. / 5. maç (ortanca) | Toplam |").AppendLine("|---|---|---|---|");
            sb.Append(DryTable(_a, sets, 100));
            sb.AppendLine().AppendLine("| Set | Biçme s | Sulama s | Çizgi s | Onarım s | İş s | Oran |").AppendLine("|---|---|---|---|---|---|---|");
            SeasonSim.WorkRatio(_a, false, out string first);
            SeasonSim.WorkRatio(_a, true, out string full);
            sb.AppendLine("| K1 başlangıç aletleri | " + first + " |").AppendLine("| K2 tam set | " + full + " |");
            sb.AppendLine().AppendLine($"_{watch.Elapsed.TotalSeconds:0} s_");
            File.WriteAllText(ReportFile, sb.ToString());
            TestContext.WriteLine(sb.ToString());
        }

        /// <summary>
        /// Tries values without touching the assets. Temp/balance_probe.txt: one
        /// variant per line, "name | seeds | League1.areaKneeShare=0.3; Growth…".
        /// </summary>
        [Test, Explicit("Calibration probe, reads Temp/balance_probe.txt.")]
        public void BalanceProbe()
        {
            var watch = Stopwatch.StartNew();
            var sb = new StringBuilder();
            foreach (string line in File.ReadAllLines(ProbeFile).Where(l => l.Contains("|")))
            {
                string[] part = line.Split('|');
                int seeds = int.Parse(part[1].Trim());
                using (BalanceAssets a = BalanceAssets.Load(part[2].Split(';').Where(x => x.Contains("="))))
                {
                    var sets = PlayerProfile.All().Select(p => (p.Name, runs: Play(a, p, seeds))).ToArray();
                    sb.AppendLine($"## {part[0].Trim()}").AppendLine(SummaryHead);
                    foreach (var s in sets) sb.AppendLine("| " + Summary(s.Name, s.runs) + " |");
                    SeasonSim.WorkRatio(a, false, out string first);
                    SeasonSim.WorkRatio(a, true, out string full);
                    sb.AppendLine($"iş/süre: {first} → {full}");
                    foreach (var s in sets) sb.AppendLine(TierTwoGrades(s.Name, s.runs));
                    foreach (var s in sets) sb.AppendLine(TimeSplit(s.Name, s.runs));
                    if (part.Length > 3)
                    {
                        sb.Append(DryTable(a, sets, seeds));
                        sb.AppendLine(OfferTable(a, sets));
                        foreach (var s in sets) sb.AppendLine(s.Name).AppendLine(DayTable(s.runs));
                    }
                }
                sb.AppendLine($"({watch.Elapsed.TotalSeconds:0} s)");
            }
            File.WriteAllText(ReportFile, sb.ToString());
        }
    }
}
