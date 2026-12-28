using System.Collections.Generic;
using System.IO;
using System.Linq;
using Greenkeeper.Core;
using Greenkeeper.EditorTools;
using Greenkeeper.Gameplay;
using Greenkeeper.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.Text;
using UnityEngine.UIElements;

namespace Greenkeeper.Tests
{
    /// <summary>
    /// M.9-UI: the UI language — font assets (Turkish coverage, only the kept
    /// weights), Turkish upper-casing, stamp / signature / HUD / morning
    /// summary / report card text rules, the basket bucket and the UXML
    /// contracts of the reworked screens (custom elements resolve).
    /// </summary>
    public class UiLanguageTests
    {
        private const string FontsDir = "Assets/_Project/UI/Fonts";

        // ---------------- fonts ----------------

        [Test]
        public void FontAssets_AreStaticSoPlayModeNeverWritesThem()
        {
            foreach (UiFontAssetBuilder.Entry e in UiFontAssetBuilder.All)
            {
                var asset = AssetDatabase.LoadAssetAtPath<FontAsset>(e.Asset);
                Assert.IsNotNull(asset, $"{e.Asset} missing — run Greenkeeper/UI/Build Font Assets.");
                Assert.That(asset.atlasPopulationMode, Is.EqualTo(AtlasPopulationMode.Static), e.Asset);
                Assert.That(asset.atlasTexture.width, Is.GreaterThan(1), $"{e.Asset}: atlas is not baked");
            }
        }

        [Test]
        public void FontAssets_CoverTheCharacterSet()
        {
            // The baked tables themselves, not the TTF: a static asset draws
            // only what it holds, or what its Barlow Regular fallback holds.
            var fallback = AssetDatabase.LoadAssetAtPath<FontAsset>(UiFontAssetBuilder.BarlowRegular.Asset);
            foreach (UiFontAssetBuilder.Entry e in UiFontAssetBuilder.All)
            {
                var asset = AssetDatabase.LoadAssetAtPath<FontAsset>(e.Asset);
                foreach (char c in UiFontAssetBuilder.CharacterSet)
                {
                    bool own = asset.characterLookupTable.ContainsKey(c);
                    bool viaFallback = asset.fallbackFontAssetTable != null &&
                                       asset.fallbackFontAssetTable.Contains(fallback) &&
                                       fallback.characterLookupTable.ContainsKey(c);
                    Assert.That(own || viaFallback, Is.True, $"{e.Asset}: no glyph for '{c}' (U+{(int)c:X4})");
                }
            }
        }

        [Test]
        public void UiTexts_UseOnlyBakedCharacters()
        {
            // "→" (shop descriptions) is in none of the six TTFs; the panel's
            // system fallback draws it, as it did with the dynamic assets.
            const string systemFallback = "→";
            string allowed = UiFontAssetBuilder.CharacterSet + systemFallback;
            foreach (string path in Directory.GetFiles("Assets/_Project/UI", "*.uxml"))
            {
                foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(
                             File.ReadAllText(path), "(?:text|label)=\"([^\"]*)\""))
                {
                    AssertBaked(m.Groups[1].Value, allowed, path);
                }
            }
            foreach (string path in Directory.GetFiles("Assets/_Project/Scripts/UI", "*.cs"))
            {
                foreach (string line in File.ReadAllLines(path).Where(l => !l.TrimStart().StartsWith("//")))
                {
                    foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(
                                 line, "\"((?:[^\"\\\\]|\\\\.)*)\""))
                    {
                        AssertBaked(System.Text.RegularExpressions.Regex.Unescape(m.Groups[1].Value), allowed, path);
                    }
                }
            }
            foreach (string guid in AssetDatabase.FindAssets("t:ScriptableObject", new[] { "Assets/_Project/Data" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var so = new SerializedObject(AssetDatabase.LoadMainAssetAtPath(path));
                for (SerializedProperty p = so.GetIterator(); p.Next(true);)
                {
                    if (p.propertyType == SerializedPropertyType.String)
                    {
                        AssertBaked(p.stringValue, allowed, path);
                    }
                }
            }
        }

        private static void AssertBaked(string text, string allowed, string path)
        {
            foreach (char c in text)
            {
                Assert.That(c < ' ' || allowed.IndexOf(c) >= 0, Is.True,
                    $"{path}: '{c}' (U+{(int)c:X4}) in \"{text}\" is not in UiFontAssetBuilder.CharacterSet");
            }
        }

        [Test]
        public void FontsFolder_KeepsOnlyTheUsedWeights()
        {
            string[] expected = UiFontAssetBuilder.All
                .Select(e => e.Ttf.Replace('\\', '/'))
                .OrderBy(p => p, System.StringComparer.Ordinal).ToArray();
            string[] actual = Directory.GetFiles(FontsDir, "*.ttf", SearchOption.AllDirectories)
                .Select(p => p.Replace('\\', '/'))
                .OrderBy(p => p, System.StringComparer.Ordinal).ToArray();
            Assert.That(actual, Is.EqualTo(expected));
        }

        // ---------------- text rules ----------------

        [Test]
        public void TrText_UppercasesTurkishLetters()
        {
            Assert.That(TrText.Upper("Yeşilvadi Amatör SK"), Is.EqualTo("YEŞİLVADİ AMATÖR SK"));
            Assert.That(TrText.Upper("ıiğüşöç"), Is.EqualTo("IİĞÜŞÖÇ"));
            Assert.That(TrText.Upper("Gün 4 bitti"), Is.EqualTo("GÜN 4 BİTTİ"));
            Assert.That(TrText.Upper(null), Is.EqualTo(""));
        }

        [Test]
        public void StampText_FollowsTheThreeLevelScale()
        {
            Assert.That(StampText.For(InspectionGrade.APlus), Is.EqualTo(StampText.Approved));
            Assert.That(StampText.For(InspectionGrade.A), Is.EqualTo(StampText.Approved));
            Assert.That(StampText.For(InspectionGrade.B), Is.EqualTo(StampText.Approved));
            Assert.That(StampText.For(InspectionGrade.C), Is.EqualTo(StampText.Conditional));
            Assert.That(StampText.For(InspectionGrade.D), Is.EqualTo(StampText.Conditional));
            Assert.That(StampText.For(InspectionGrade.F), Is.EqualTo(StampText.Insufficient));
            Assert.That(StampText.Score(89.4f), Is.EqualTo("89 / 100"));
        }

        [Test]
        public void SignaturePath_IsDeterministicPerSeed()
        {
            int a = SignaturePath.Seed("Saha sorumlusu");
            Assert.That(SignaturePath.Seed("Saha sorumlusu"), Is.EqualTo(a));
            Assert.That(SignaturePath.Seed("Yeşilvadi Amatör SK"), Is.Not.EqualTo(a));
            Vector2[] p1 = SignaturePath.Build(a);
            Vector2[] p2 = SignaturePath.Build(a);
            Assert.That(p1.Length, Is.EqualTo(SignaturePath.PointCount));
            Assert.That(p2, Is.EqualTo(p1));
            Assert.That(SignaturePath.Build(a + 1), Is.Not.EqualTo(p1));
            foreach (Vector2 p in p1)
            {
                Assert.That(p.x, Is.InRange(-0.01f, 1.01f));
                Assert.That(p.y, Is.InRange(-0.01f, 1.01f));
            }
        }

        [Test]
        public void DayIndicator_HudBlocks()
        {
            var s = new DayStatus { Day = 3, DaysUntilMatch = 2, Time01 = 0.6f };
            Assert.That(DayIndicatorText.DayNumber(s), Is.EqualTo("GÜN 3"));
            Assert.That(DayIndicatorText.MatchCountdown(s), Is.EqualTo("MAÇA 2 GÜN"));
            s.DaysUntilMatch = 1;
            Assert.That(DayIndicatorText.MatchCountdown(s), Is.EqualTo("MAÇ YARIN"));
            s.IsMatchDay = true;
            s.DaysUntilMatch = 0;
            Assert.That(DayIndicatorText.MatchCountdown(s), Is.EqualTo("MAÇ GÜNÜ"));
            s = new DayStatus { Day = 1, DaysUntilMatch = -1 };
            Assert.That(DayIndicatorText.MatchCountdown(s), Is.EqualTo(""), "no contract: no countdown");

            Assert.That(DayIndicatorText.Phase(0.1f, false), Is.EqualTo(DayIndicatorText.PhaseMorning));
            Assert.That(DayIndicatorText.Phase(0.3f, false), Is.EqualTo(DayIndicatorText.PhaseNoon));
            Assert.That(DayIndicatorText.Phase(0.6f, false), Is.EqualTo(DayIndicatorText.PhaseAfternoon));
            Assert.That(DayIndicatorText.Phase(0.8f, false), Is.EqualTo(DayIndicatorText.PhaseEvening));
            Assert.That(DayIndicatorText.Phase(0.3f, true), Is.EqualTo(DayIndicatorText.PhaseEvening), "dusk warning reads AKŞAM");

            Assert.That(DayIndicatorText.CutHeight(25f), Is.EqualTo("KESİM 25 MM"));
            Assert.That(DayIndicatorText.BasketText(0.704f, false), Is.EqualTo("%70"));
            Assert.That(DayIndicatorText.BasketText(1f, true), Is.EqualTo("DOLU"));
            Assert.That(DayIndicatorText.ClubMark("Yeşilvadi Amatör SK"), Is.EqualTo("YA"));
            Assert.That(DayIndicatorText.ClubMark("Kuzeyliman Belediyespor"), Is.EqualTo("KB"));
            Assert.That(DayIndicatorText.ClubMark(""), Is.EqualTo("—"));
        }

        [Test]
        public void MowerCutInfo_BasketBucketIsWholeFlooredPercent()
        {
            Assert.That(MowerCutInfo.BasketPercent(0f), Is.EqualTo(0));
            Assert.That(MowerCutInfo.BasketPercent(0.0099f), Is.EqualTo(0));
            Assert.That(MowerCutInfo.BasketPercent(0.01f), Is.EqualTo(1));
            Assert.That(MowerCutInfo.BasketPercent(0.999f), Is.EqualTo(99), "never 100 before the basket is full");
            Assert.That(MowerCutInfo.BasketPercent(1f), Is.EqualTo(100));
            Assert.That(MowerCutInfo.BasketPercent(-1f), Is.EqualTo(0));
            Assert.That(MowerCutInfo.BasketPercent(2f), Is.EqualTo(100));
        }

        [Test]
        public void MorningSummary_KeepsTheOldLinesAndSplitsTheMatchDayNote()
        {
            var report = new DayReport
            {
                Day = 4, AverageGrowthMm = 2f, DriedCellCount = 0, AverageMoistureDelta = -1f,
                NextMatchInDays = 0, MatchPlayed = false, ErodedCellCount = 2500, ErosionSpreadCellCount = 90, CellCount = 29680,
            };
            MorningSummaryText.Summary s = MorningSummaryText.Build(report, false, default, false, default);
            Assert.That(s.Title, Is.EqualTo("GÜN 4 BİTTİ"));
            Assert.That(s.Footer, Is.EqualTo("[Enter / Esc] Gün 5 — yeni güne başla"));
            Assert.That(s.MatchDayNote, Is.EqualTo(MorningSummaryText.MatchDayWarning));
            string[] texts = s.Lines.Select(l => l.Text).ToArray();
            Assert.That(texts.Length, Is.EqualTo(4));
            StringAssert.StartsWith("Gece: çim 2,0 mm uzadı", texts[0]);
            Assert.That(texts[1], Is.EqualTo("Kuruyan yer yok"));
            Assert.That(texts[2], Is.EqualTo("Gece zemin nemi 1 puan azaldı"));
            Assert.That(texts[3], Is.EqualTo("Onarılmayan hasar büyüdü: sahanın %9'u"));
            Assert.That(s.Lines[3].Red, Is.True, "erosion: red ink");
            Assert.That(s.Lines.Take(3).Any(l => l.Red), Is.False);

            report.NextMatchInDays = 2;
            report.ErodedCellCount = 0;
            report.ErosionSpreadCellCount = 0;
            report.MatchPlayed = true;
            var match = new MatchDamageReport { Day = 4, DivotCount = 12, BaldRatio = 0.05f, WetBoostAvg = 1.2f };
            var income = new EconomyDelta
            {
                Reason = EconomyChangeReason.MatchIncome, Day = 4, Change = 1250, Balance = 3250,
                PromotionEarned = true, NextClubName = "Kuzeyliman Belediyespor", NextTier = 2,
            };
            s = MorningSummaryText.Build(report, true, match, true, income);
            Assert.That(s.MatchDayNote, Is.EqualTo(""));
            texts = s.Lines.Select(l => l.Text).ToArray();
            Assert.That(texts[0], Is.EqualTo("Maçta 12 yerde çim söküldü, sahanın %5'i kel"));
            Assert.That(texts[1], Is.EqualTo("Islak zemin hasarı artırdı."));
            StringAssert.StartsWith("Maç geliri ", texts[2]);
            Assert.That(texts[3], Is.EqualTo("TERFİ: Kuzeyliman Belediyespor (Kademe 2) teklif gönderdi"));
            Assert.That(s.Lines[3].Red, Is.True, "promotion: red ink");
            Assert.That(texts.Last(), Is.EqualTo("Maç: 2 gün sonra"));
        }

        [TestCase(0.001f, "%1'den azı")]
        [TestCase(0.02f, "%2'si")]
        [TestCase(0.03f, "%3'ü")]
        [TestCase(0.16f, "%16'sı")]
        [TestCase(0.09f, "%9'u")]
        [TestCase(0.1f, "%10'u")]
        [TestCase(0.2f, "%20'si")]
        [TestCase(0.4f, "%40'ı")]
        [TestCase(0.7f, "%70'i")]
        [TestCase(1f, "%100'ü")]
        public void ShareOf_HasTheRightSuffix(float share, string expected) => Assert.That(TrText.ShareOf(share), Is.EqualTo(expected));

        /// <summary>Words of the code that say nothing to a player: grid cells, strokes, ticks.</summary>
        [Test]
        public void PlayerTexts_HaveNoInternalTerms()
        {
            var internalTerm = new System.Text.RegularExpressions.Regex(
                @"\b(hücre\w*|grid|ızgara\w*|stroke\w*|tick\w*|debi\w*|drenaj\w*|cell\w*)\b",
                System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            var texts = new List<(string text, string path)>();
            foreach (string path in Directory.GetFiles("Assets/_Project/UI", "*.uxml"))
            {
                foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(
                             File.ReadAllText(path), "(?:text|label)=\"([^\"]*)\""))
                {
                    texts.Add((m.Groups[1].Value, path));
                }
            }
            foreach (string path in Directory.GetFiles("Assets/_Project/Scripts/UI", "*.cs"))
            {
                foreach (string line in File.ReadAllLines(path).Where(l => !l.TrimStart().StartsWith("//") && !l.Contains("Tooltip")))
                {
                    foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(
                                 line, "\"((?:[^\"\\\\]|\\\\.)*)\""))
                    {
                        // Only what is printed: names in {braces} are code.
                        string text = System.Text.RegularExpressions.Regex.Replace(m.Groups[1].Value, @"\{[^}]*\}", "");
                        if (text.Any(c => c > 127) || text.Contains(' '))
                        {
                            texts.Add((text, path));
                        }
                    }
                }
            }
            foreach (string guid in AssetDatabase.FindAssets("t:ShopCatalogSO t:InspectionItemSO t:LeagueStandardSO t:ContractSO",
                         new[] { "Assets/_Project/Data" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var so = new SerializedObject(AssetDatabase.LoadMainAssetAtPath(path));
                for (SerializedProperty p = so.GetIterator(); p.Next(true);)
                {
                    if (p.propertyType == SerializedPropertyType.String && p.name != "m_EditorClassIdentifier")
                    {
                        texts.Add((p.stringValue, path));
                    }
                }
            }
            Assert.That(texts.Count, Is.GreaterThan(200), "the search found the texts");
            foreach ((string text, string path) in texts)
            {
                Assert.That(internalTerm.IsMatch(text), Is.False, $"{path}: \"{text}\"");
            }
        }

        [Test]
        public void RainyMatchDay_TellsToWaitForTheRainToStop()
        {
            const string warning = "Maçtan önce yağmurun dinmesini bekle, birikintileri çatalla boşalt";
            foreach (WeatherKind weather in System.Enum.GetValues(typeof(WeatherKind)))
            {
                foreach (bool matchToday in new[] { false, true })
                {
                    var c = new DayConditions
                    {
                        Today = new DayPlan { Day = 7, Weather = weather },
                        Tomorrow = new DayPlan { Day = 8 },
                        TrainingPlaceToday = -1, TrainingPlaceTomorrow = -1, PayMultiplier = 1f, DerbyPayMultiplier = 1.6f
                    };
                    List<MorningSummaryText.Line> lines = DayConditionsText.MorningLines(c, matchToday);
                    int at = lines.FindIndex(l => l.Text == warning);
                    bool expected = matchToday && weather == WeatherKind.Rain;
                    Assert.That(at, Is.EqualTo(expected ? 1 : -1), $"{weather}, match today: {matchToday}");
                    if (weather == WeatherKind.Rain)
                    {
                        Assert.That(lines.FindAll(l => l.Text.Contains("çatalla")).Count, Is.EqualTo(1), "the fork is named once");
                    }
                    if (expected)
                    {
                        Assert.That(lines[at].Red, Is.True);
                    }
                }
            }
        }

        [Test]
        public void DayConditions_HudAndMorningNote()
        {
            var c = new DayConditions
            {
                Today = new DayPlan { Day = 6, Weather = WeatherKind.Hot },
                Tomorrow = new DayPlan { Day = 7, Event = DayEventKind.Derby },
                TrainingPlaceToday = -1, TrainingPlaceTomorrow = -1, GradeOffset = 0f, PayMultiplier = 1f, DerbyPayMultiplier = 1.6f
            };
            Assert.That(DayConditionsText.HudWeather(c), Is.EqualTo("BUGÜN SICAK · YARIN AÇIK"));
            Assert.That(DayConditionsText.HudEvent(c), Is.Empty);
            List<MorningSummaryText.Line> lines = DayConditionsText.MorningLines(c, false);
            Assert.That(lines.Count, Is.EqualTo(2));
            Assert.That(lines[0].Red, Is.True, "a hard day");
            Assert.That(lines[1].Text, Is.EqualTo("Yarın hava açık. Derbi günü, ödeme 1,6 katı: eksikleri bugünden kapat"));

            c.Today = c.Tomorrow;
            c.GradeOffset = 4f;
            c.PayMultiplier = 1.6f;
            c.Tomorrow = new DayPlan { Day = 8, Event = DayEventKind.YouthTraining };
            c.TrainingPlaceTomorrow = 1;
            lines = DayConditionsText.MorningLines(c, true);
            Assert.That(DayConditionsText.HudEvent(c), Is.EqualTo("DERBİ"));
            Assert.That(lines[1].Text, Is.EqualTo("Bugün derbi: denetim 4 puan daha sert, ödeme 1,6 katı"));
            Assert.That(lines[2].Text, Does.Contain("orta saha, karşı kenar"));
        }

        [Test]
        public void WeatherAdvice_ChangesThePlanOfTheDay()
        {
            var c = new DayConditions { Today = new DayPlan { Day = 3 }, Tomorrow = new DayPlan { Day = 4, Weather = WeatherKind.Rain } };
            Assert.That(DayConditionsText.HudWeather(c), Is.EqualTo("BUGÜN AÇIK · YARIN YAĞMUR"));
            Assert.That(DayConditionsText.MorningLines(c, false)[0].Text, Is.EqualTo("Bugün hava açık: biçmek için iyi gün"));
            Assert.That(DayConditionsText.MorningLines(c, false)[1].Text, Is.EqualTo("Yarın yağmur var, bugün sulamana gerek yok"));
            Assert.That(DayConditionsText.MorningLines(c, true)[1].Text, Does.Contain("maç bu akşam"), "the rain comes too late for this match");
            c.Today = c.Tomorrow;
            c.Tomorrow = new DayPlan { Day = 5, Weather = WeatherKind.Hot };
            Assert.That(DayConditionsText.MorningLines(c, false)[0].Text, Does.StartWith("Bugün hava yağmurlu: sulama yapma"));
            Assert.That(DayConditionsText.MorningLines(c, false)[1].Text, Does.StartWith("Yarın hava sıcak: biçmeyi bugün ilerlet"));
        }

        [Test]
        public void FirstMorning_TellsTheMatchAndTheCuttingRule()
        {
            MorningSummaryText.Summary s = MorningSummaryText.FirstDay(1, 1);
            Assert.That(s.Title, Is.EqualTo("GÜN 1"));
            Assert.That(s.Lines.Select(l => l.Text), Is.EqualTo(new[]
            {
                "İlk maç: yarın", "Çimin üçte birinden fazlasını tek seferde kesme, yoksa sararır."
            }));
        }

        /// <summary>The place names in the note are where the zone really is (shed: +X goal, +Z touchline).</summary>
        [Test]
        public void TrainingPlace_NamesMatchTheZone()
        {
            var events = ScriptableObject.CreateInstance<DayEventProfileSO>();
            var half = new Vector2(52.5f, 34f);
            for (uint seed = 1; seed < 40; seed++)
            {
                Rect zone = DayEvents.TrainingZone(seed, half, events, out int place);
                string name = DayConditionsText.Place(place);
                Assert.That(name.Contains("kulübeye uzak kale"), Is.EqualTo(zone.center.x < -5f), name);
                Assert.That(name.Contains("kulübe tarafındaki kale"), Is.EqualTo(zone.center.x > 5f), name);
                Assert.That(name.Contains("karşı kenar"), Is.EqualTo(zone.center.y < 0f), name);
            }
            UnityEngine.Object.DestroyImmediate(events);
        }

        [Test]
        public void ReportCardText_FormFieldsAndEconomyBranches()
        {
            var r = new InspectionReport
            {
                Day = 5, LeagueName = "Amatör Lig", Tier = 1, IsMatchDay = true, DaysUntilNextMatch = 0,
                ClubName = "Yeşilvadi Amatör SK",
            };
            Assert.That(ReportCardText.FormNumber(r), Is.EqualTo("No. 005 · MAÇ ÖNCESİ"));
            Assert.That(ReportCardText.League(r), Is.EqualTo("Amatör Lig · Kademe 1"));
            Assert.That(ReportCardText.Date(r), Is.EqualTo("Gün 5"));
            Assert.That(ReportCardText.NextMatch(r), Is.EqualTo("Bu akşam"));

            ReportCardText.EconomyLines pending = ReportCardText.Economy(r, false, default);
            Assert.That(pending.Amount, Is.EqualTo("…"));

            r.IsMatchDay = false;
            r.DaysUntilNextMatch = 1;
            Assert.That(ReportCardText.FormNumber(r), Is.EqualTo("No. 005 · GÜNLÜK"));
            Assert.That(ReportCardText.NextMatch(r), Is.EqualTo("Yarın"));
            r.DaysUntilNextMatch = 3;
            Assert.That(ReportCardText.NextMatch(r), Is.EqualTo("3 gün sonra"));
            ReportCardText.EconomyLines idle = ReportCardText.Economy(r, false, default);
            Assert.That(idle.Visible, Is.True);
            Assert.That(idle.Detail, Is.EqualTo("Bugün maç yok · gelir maç günü ödenir"));
            r.DaysUntilNextMatch = -1;
            Assert.That(ReportCardText.NextMatch(r), Is.EqualTo("—"));
            Assert.That(ReportCardText.Economy(r, false, default).Visible, Is.False, "no contract: hidden");
        }

        // ---------------- UXML contracts ----------------

        private static VisualElement Clone(string path)
        {
            var tree = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(path);
            Assert.IsNotNull(tree, path);
            return tree.CloneTree();
        }

        private static void AssertHas<T>(VisualElement root, params string[] names) where T : VisualElement
        {
            foreach (string name in names)
            {
                Assert.IsNotNull(root.Q<T>(name), $"{typeof(T).Name} '{name}' missing");
            }
        }

        [Test]
        public void ReportCard_IsAClippedForm()
        {
            VisualElement root = Clone(StadiumSceneBuilder.ReportCardUxmlPath);
            AssertHas<VisualElement>(root, "report-card-root", "sheet", "board", "panel", "items", "economy");
            AssertHas<Label>(root, "title", "match-badge", "club", "league", "date", "next-match",
                "total-score", "feedback", "income", "income-detail", "promotion", "total-grade");
            AssertHas<Button>(root, "continue", "shop");
            AssertHas<StampElement>(root, "stamp");
            AssertHas<SignatureElement>(root, "inspector-signature");
            Assert.That(root.Q<VisualElement>("panel").ClassListContains("paper"), Is.True);
            Assert.That(root.Q<VisualElement>("board").ClassListContains("clipboard"), Is.True);
        }

        [Test]
        public void Contract_HasFieldsAndTwoSignatures()
        {
            VisualElement root = Clone(StadiumSceneBuilder.ContractPanelUxmlPath);
            AssertHas<VisualElement>(root, "contract-root", "sheet", "board", "panel", "terms");
            AssertHas<Label>(root, "title", "club", "league", "schedule", "first-match", "fee", "inspection", "duty");
            AssertHas<SignatureElement>(root, "club-signature", "player-signature");
            AssertHas<Button>(root, "accept");
        }

        [Test]
        public void Shop_RowsScrollInsideThePaper()
        {
            VisualElement root = Clone(StadiumSceneBuilder.ShopUxmlPath);
            AssertHas<VisualElement>(root, "shop-root", "sheet", "board", "panel");
            AssertHas<Label>(root, "title", "balance", "subtitle", "message");
            AssertHas<Button>(root, "close");
            ScrollView offers = root.Q<ScrollView>("offers");
            Assert.IsNotNull(offers, "offers is a ScrollView");
            Assert.That(root.Q<VisualElement>("panel").Contains(offers), Is.True, "rows scroll inside the paper");
            Assert.That(root.Q<VisualElement>("panel").Contains(root.Q<Button>("close")), Is.False, "close button outside the paper");
        }

        [Test]
        public void Shop_BuyableFirst_OwnedLast()
        {
            int[] order = ShopScreen.Order(new[]
            {
                PurchaseResult.AlreadyOwned, PurchaseResult.Locked, PurchaseResult.InsufficientFunds, PurchaseResult.Ok,
                PurchaseResult.NeedsPrevious, PurchaseResult.Ok, PurchaseResult.AlreadyOwned
            });
            Assert.That(order, Is.EqualTo(new[] { 3, 5, 2, 4, 1, 0, 6 }));
        }

        [Test]
        public void MorningSummary_IsATapedNote()
        {
            VisualElement root = Clone(StadiumSceneBuilder.MorningSummaryUxmlPath);
            AssertHas<VisualElement>(root, "morning-root", "summary-note", "summary-lines", "match-note");
            AssertHas<Label>(root, "summary-title", "summary-footer", "match-note-text");
            Assert.That(root.Q<VisualElement>("summary-note").ClassListContains("note"), Is.True);
            Assert.That(root.Q<VisualElement>("match-note").ClassListContains("note"), Is.True);
        }

        [Test]
        public void MainMenu_UsesTheSlantedPanelPitchAndSaveNote()
        {
            VisualElement root = Clone(StadiumSceneBuilder.MainMenuUxmlPath);
            AssertHas<SlantBlock>(root, "menu-side");
            AssertHas<PitchArt>(root, "pitch");
            AssertHas<VisualElement>(root, "last-save-note");
            AssertHas<Label>(root, "last-save", "menu-footer");
            Assert.That(root.Q<Label>("menu-footer").text,
                Is.EqualTo("Poyraz Akyol"));
            Assert.That(root.Q<Button>("continue").Contains(root.Q<Label>("continue-detail")), Is.True,
                "save summary sits inside the DEVAM ET bar");
        }

        [Test]
        public void InkCover_KeepsLabelsLeafAndStartsOpen()
        {
            // M.9-UI bug: a cover added as a Label child made the label a
            // non-leaf node, its text stopped being measured and it collapsed.
            var field = new VisualElement();
            var value = new Label("Yeşilvadi Amatör SK");
            field.Add(value);
            DocumentReveal.AddCover(value);
            Assert.That(value.hierarchy.childCount, Is.EqualTo(0), "label stays a layout leaf");
            VisualElement cover = DocumentReveal.CoverOf(value);
            Assert.IsNotNull(cover);
            Assert.That(cover.hierarchy.parent, Is.SameAs(field), "cover is the label's sibling");
            Assert.That(cover.ClassListContains(DocumentReveal.CoverClosedClass), Is.False,
                "open by default: readable without the entrance");
            DocumentReveal.AddCover(value);
            Assert.That(field.childCount, Is.EqualTo(2), "added once");

            var container = new VisualElement();
            DocumentReveal.AddCover(container);
            Assert.That(DocumentReveal.CoverOf(container)?.hierarchy.parent, Is.SameAs(container), "containers keep a child cover");

            var f = new Label("F");
            VisualElement box = InkCircle.Around(f);
            Assert.That(f.hierarchy.childCount, Is.EqualTo(0), "F loop is the label's sibling");
            Assert.That(box.Q<InkCircle>(), Is.Not.Null);
        }

        [Test]
        public void Uxml_NoTermProjectText()
        {
            foreach (string path in Directory.GetFiles("Assets/_Project/UI", "*.uxml"))
            {
                StringAssert.DoesNotContain("Dönem Projesi", File.ReadAllText(path), path);
            }
        }

        [Test]
        public void Uxml_NoLabelHasChildren()
        {
            foreach (string path in Directory.GetFiles("Assets/_Project/UI", "*.uxml"))
            {
                VisualElement root = Clone(path.Replace('\\', '/'));
                root.Query<Label>().ForEach(l =>
                    Assert.That(l.hierarchy.childCount, Is.EqualTo(0), $"{path}: Label '{l.name}' has children (text is no longer measured)"));
            }
        }

        [Test]
        public void Theme_ImportsTheGreenkeeperSheet()
        {
            string tss = File.ReadAllText(StadiumSceneBuilder.ThemePath);
            StringAssert.Contains("GreenkeeperTheme.uss", tss);
            Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<StyleSheet>("Assets/_Project/UI/GreenkeeperTheme.uss"));
        }
    }
}
