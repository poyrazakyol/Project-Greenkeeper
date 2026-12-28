using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Greenkeeper.Core;
using Greenkeeper.EditorTools;
using Greenkeeper.Gameplay;
using Greenkeeper.Pitch;
using NUnit.Framework;
using Unity.Mathematics;
using UnityEditor;
using UnityEngine;

namespace Greenkeeper.Tests
{
    /// <summary>
    /// M.8a SaveCodec: a captured game survives encode → bytes → decode
    /// bit-for-bit (grid, strokes, every STAT/META field incl. float bit
    /// patterns, GPU layers), through the real file path too; and every
    /// damaged / incompatible save is refused with the right error code
    /// without an exception (container-level damage: SaveFormatTests).
    /// </summary>
    public class SaveRoundTripTests
    {
        private const int W = 212;
        private const int H = 140;
        private const float Cell = 0.5f;

        private string _dir;

        [SetUp]
        public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "gk_save_rt_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_dir))
            {
                Directory.Delete(_dir, true);
            }
        }

        // Floats chosen to break a decimal round-trip that is not shortest-exact.
        private static readonly float[] HardFloats =
        {
            0.1f, 1f / 3f, 0.7f, 123456.789f, 1e-7f, -0f, 3.4028235e38f, 1.17549435e-38f, 0.30000001f, 16777217f,
            -2.7182817f, 0.999999940f
        };

        private static SaveGame SampleGame(int seed, bool withGpu = true)
        {
            var rng = new System.Random(seed);
            var cells = new CellState[W * H];
            for (int i = 0; i < cells.Length; i++)
            {
                cells[i] = new CellState
                {
                    GrassHeightMm = new half((float)(rng.NextDouble() * 60.0)),
                    Health = (byte)rng.Next(101),
                    Moisture = (byte)rng.Next(101),
                    Compaction = (byte)rng.Next(101),
                    Damage = (byte)(rng.Next(4) == 0 ? rng.Next(101) : 0),
                    PaintCoverage = (byte)(rng.Next(10) == 0 ? rng.Next(101) : 0),
                    ZoneId = (byte)rng.Next(6),
                    PatternDirX = new half((float)(rng.NextDouble() * 2.0 - 1.0)),
                    PatternDirY = new half((float)(rng.NextDouble() * 2.0 - 1.0)),
                    RegrowthNights = (byte)rng.Next(4)
                };
            }
            var strokes = new List<LineStroke>();
            for (int s = 0; s < 5; s++)
            {
                var stroke = new LineStroke();
                for (int p = 0; p < 40 + s; p++)
                {
                    stroke.Points.Add(new Vector2((float)(rng.NextDouble() * 105 - 52.5), (float)(rng.NextDouble() * 68 - 34)));
                }
                strokes.Add(stroke);
            }

            PitchGpuSnapshot gpu = null;
            if (withGpu)
            {
                gpu = new PitchGpuSnapshot();
                gpu.Layers.Add(RandomLayer(rng, GpuLayer.Pattern, 64, 32, 4));
                gpu.Layers.Add(RandomLayer(rng, GpuLayer.Paint, 128, 64, 1));
            }

            return new SaveGame
            {
                Meta = new SaveMetaDto
                {
                    gameVersion = "0.8.0",
                    savedAtUtc = "2026-12-16T10:00:00.0000000Z",
                    reason = "Debug",
                    day = 4,
                    time01 = HardFloats[1],
                    balance = 4321,
                    tier = 2,
                    clubName = "Yeşilvadi Amatör SK — “ğüşiöç”",
                    playSeconds = HardFloats[3],
                    stadiumId = "Stadium_Default"
                },
                State = new SaveStateDto
                {
                    day = 4,
                    time01 = HardFloats[0],
                    timeScaleIndex = 2,
                    hasContract = true,
                    contractId = "Contract_Tier1_Amateur",
                    contractStartDay = 1,
                    contractIsPromotion = false,
                    queuedContractId = "Contract_Tier2_ThirdLeague",
                    queuedIsPromotion = true,
                    balance = 4321,
                    streak = 2,
                    ownedMask = 0b101,
                    promotionQueued = true,
                    mowerId = "Tool_PushMower_Pro",
                    linerId = "Tool_PushLiner",
                    hoseId = "Tool_PushHose_Pro",
                    repairId = "Tool_DivotFork",
                    selectedTool = 4,
                    mowerHeightStep = 1,
                    basketFillL = HardFloats[2],
                    hosePressureStep = 2,
                    playerPosition = new Vector3(HardFloats[4], HardFloats[8], HardFloats[10]),
                    playerYawDeg = HardFloats[9],
                    cameraPitchDeg = HardFloats[11],
                    hasPlayedMatch = true,
                    lastMatch = new SaveMatchReportDto
                    {
                        day = 3, divotCount = 41, damagedCellCount = 900, baldCellCount = 120,
                        addedDamageAvg = HardFloats[5], wetBoostAvg = HardFloats[6], longGrassBoostAvg = HardFloats[7],
                        baldRatio = HardFloats[1]
                    },
                    tickTimer = HardFloats[2],
                    moistureTime01 = HardFloats[4],
                    careerSeed = 4000000007u,
                    today = new SaveDayPlanDto { day = 4, weather = (int)WeatherKind.Rain, dayEvent = 0, seed = 3999999979u },
                    tomorrow = new SaveDayPlanDto { day = 5, weather = 0, dayEvent = (int)DayEventKind.Derby, seed = 17u },
                    moleHeaps = new List<SavePointDto> { new SavePointDto { x = HardFloats[8], z = HardFloats[10] } },
                    fuelSeconds = HardFloats[1],
                    sprinklerId = "Sprinkler_Pair",
                    sprinklers = new List<SavePointDto>
                    {
                        new SavePointDto { x = HardFloats[0], z = HardFloats[2] }, new SavePointDto { x = -12.5f, z = 7f }
                    },
                    sprinklerDebt = HardFloats[11],
                    repairReferenceBaldCells = 57,
                    mowCelebrationFired = true,
                    season = new SaveSeasonDto
                    {
                        version = SaveSeasonDto.CurrentVersion,
                        matches = new List<SaveSeasonMatchDto>
                        {
                            new SaveSeasonMatchDto { day = 2, tier = 1, score = HardFloats[1], grade = 2, income = 1000 },
                            new SaveSeasonMatchDto { day = 5, tier = 1, score = HardFloats[11], grade = 1, income = 1250 },
                            new SaveSeasonMatchDto { day = 7, tier = 2, score = HardFloats[8], grade = 3, income = 1250, derby = true }
                        },
                        promotionDay = 5,
                        completed = true,
                        completedDay = 13,
                        screenPending = true,
                        partialLog = false
                    }
                },
                GridWidth = W,
                GridHeight = H,
                CellSize = Cell,
                Cells = cells,
                Strokes = strokes,
                Gpu = gpu
            };
        }

        private static GpuLayerData RandomLayer(System.Random rng, GpuLayer layer, int w, int h, int bpp)
        {
            var raw = new byte[w * h * bpp];
            rng.NextBytes(raw);
            return new GpuLayerData { Layer = layer, Width = w, Height = h, BytesPerPixel = bpp, Raw = raw };
        }

        private static byte[] Encode(SaveGame game)
        {
            var outcome = new SaveOutcome();
            return SaveCodec.Encode(game, ref outcome).ToBytes();
        }

        private static SaveLoadError Decode(byte[] bytes, SaveCompatibility compat, out SaveGame game)
        {
            game = null;
            SaveLoadError parse = SaveContainer.TryParse(bytes, out SaveContainer container);
            return parse != SaveLoadError.None ? parse : SaveCodec.TryDecode(container, compat, out game);
        }

        /// <summary>M.10d: pictures survive, saves without them open, unreadable ones never cost the save.</summary>
        [Test]
        public void SeasonPhotos_AreOptional_AndNeverCostTheSave()
        {
            byte[] Jpg(int seed, int size)
            {
                var bytes = new byte[size];
                new System.Random(seed).NextBytes(bytes);
                bytes[0] = 0xFF;
                bytes[1] = 0xD8;
                return bytes;
            }
            SaveGame Decode(SaveGame source, Action<SaveContainer> damage = null)
            {
                var outcome = new SaveOutcome();
                SaveContainer container = SaveCodec.Encode(source, ref outcome);
                damage?.Invoke(container);
                Assert.That(SaveCodec.TryDecode(container, Compat(), out SaveGame loaded), Is.EqualTo(SaveLoadError.None));
                return loaded;
            }

            SaveGame game = SampleGame(5, withGpu: false);
            Assert.That(Decode(game).Photos, Is.Empty, "no pictures yet");
            game.Photos = new List<SeasonPhoto>
            {
                new SeasonPhoto { Day = 2, Tier = 1, Jpg = Jpg(1, 60000) }, new SeasonPhoto { Day = 13, Tier = 2, Jpg = Jpg(2, 71234) }
            };
            List<SeasonPhoto> photos = Decode(game).Photos;
            Assert.That(photos.Select(p => (p.Day, p.Tier)), Is.EqualTo(new[] { (2, 1), (13, 2) }));
            Assert.That(photos[0].Jpg, Is.EqualTo(game.Photos[0].Jpg));
            Assert.That(photos[1].Jpg, Is.EqualTo(game.Photos[1].Jpg));

            byte[] good = SeasonPhotoCodec.Encode(game.Photos);
            foreach (byte[] bad in new[] { new byte[0], new byte[] { 9, 1 }, good.Take(good.Length - 100).ToArray(), good.Take(30).ToArray() })
            {
                Assert.That(Decode(game, c => c.Set(SaveCodec.PhotosId, bad)).Photos, Is.Empty, $"{bad.Length} bytes");
            }
        }

        private static SaveCompatibility Compat() => new SaveCompatibility
        {
            StadiumId = "Stadium_Default",
            GridWidth = W,
            GridHeight = H,
            CellSize = Cell,
            KnownAssetIds = new HashSet<string>
            {
                "Contract_Tier1_Amateur", "Contract_Tier2_ThirdLeague", "Tool_PushMower_Pro", "Tool_PushLiner",
                "Tool_PushHose_Pro", "Tool_DivotFork", "Sprinkler_Pair"
            }
        };

        /// <summary>
        /// Bit-exact, except signed zero: JsonUtility writes -0f as "0". The two
        /// are equal in every comparison and in all arithmetic the game does
        /// (yaw/pitch/positions feed Euler angles and sums), so -0 → +0 is the
        /// one accepted, documented change.
        /// </summary>
        private static void AssertFloatExact(float expected, float actual, string name)
        {
            if (expected == 0f && actual == 0f)
            {
                return;
            }
            Assert.That(BitConverter.SingleToInt32Bits(actual), Is.EqualTo(BitConverter.SingleToInt32Bits(expected)), name);
        }

        /// <summary>Every public field, floats compared by bit pattern (JsonUtility must be shortest-exact).</summary>
        private static void AssertFieldsBitEqual(object expected, object actual, string path)
        {
            foreach (var f in expected.GetType().GetFields())
            {
                object a = f.GetValue(expected);
                object b = f.GetValue(actual);
                string name = path + "." + f.Name;
                if (a is float fa)
                {
                    AssertFloatExact(fa, (float)b, name);
                }
                else if (a is Vector3 va)
                {
                    var vb = (Vector3)b;
                    AssertFloatExact(va.x, vb.x, name + ".x");
                    AssertFloatExact(va.y, vb.y, name + ".y");
                    AssertFloatExact(va.z, vb.z, name + ".z");
                }
                else if (a is List<SavePointDto> pa)
                {
                    var pb = (List<SavePointDto>)b;
                    Assert.That(pb.Count, Is.EqualTo(pa.Count), name);
                    for (int i = 0; i < pa.Count; i++)
                    {
                        AssertFieldsBitEqual(pa[i], pb[i], $"{name}[{i}]");
                    }
                }
                else if (a is SaveMatchReportDto || a is SaveDayPlanDto)
                {
                    AssertFieldsBitEqual(a, b, name);
                }
                else if (a is SaveSeasonDto sa)
                {
                    var sb = (SaveSeasonDto)b;
                    Assert.That(sb.version, Is.EqualTo(sa.version), name + ".version");
                    Assert.That(sb.promotionDay, Is.EqualTo(sa.promotionDay), name + ".promotionDay");
                    Assert.That(sb.completed, Is.EqualTo(sa.completed), name + ".completed");
                    Assert.That(sb.completedDay, Is.EqualTo(sa.completedDay), name + ".completedDay");
                    Assert.That(sb.screenPending, Is.EqualTo(sa.screenPending), name + ".screenPending");
                    Assert.That(sb.partialLog, Is.EqualTo(sa.partialLog), name + ".partialLog");
                    Assert.That(sb.matches.Count, Is.EqualTo(sa.matches.Count), name + ".matches");
                    for (int i = 0; i < sa.matches.Count; i++)
                    {
                        AssertFieldsBitEqual(sa.matches[i], sb.matches[i], $"{name}.matches[{i}]");
                    }
                }
                else
                {
                    Assert.That(b, Is.EqualTo(a), name);
                }
            }
        }

        private static void AssertGameEqual(SaveGame a, SaveGame b)
        {
            AssertFieldsBitEqual(a.State, b.State, "State");
            AssertFieldsBitEqual(a.Meta, b.Meta, "Meta");
            Assert.That(b.GridWidth, Is.EqualTo(a.GridWidth));
            Assert.That(b.GridHeight, Is.EqualTo(a.GridHeight));
            Assert.That(b.CellSize, Is.EqualTo(a.CellSize));
            Assert.That(PitchGridSerializer.FieldBytes(b.Cells), Is.EqualTo(PitchGridSerializer.FieldBytes(a.Cells)), "Grid bytes");
            Assert.That(LineStrokeCodec.Encode(b.Strokes), Is.EqualTo(LineStrokeCodec.Encode(a.Strokes)), "Strokes");
            if (a.Gpu == null)
            {
                Assert.IsNull(b.Gpu);
                return;
            }
            Assert.That(b.Gpu.Layers.Count, Is.EqualTo(a.Gpu.Layers.Count));
            foreach (GpuLayerData layer in a.Gpu.Layers)
            {
                GpuLayerData other = b.Gpu.Get(layer.Layer);
                Assert.IsNotNull(other, layer.Layer.ToString());
                Assert.That(other.Raw, Is.EqualTo(layer.Raw), layer.Layer + " bytes");
            }
        }

        [Test]
        public void Codec_RoundTrip_IsBitExact()
        {
            SaveGame game = SampleGame(1);
            Assert.That(Decode(Encode(game), Compat(), out SaveGame loaded), Is.EqualTo(SaveLoadError.None));
            AssertGameEqual(game, loaded);
            Assert.That(loaded.Meta.formatVersion, Is.EqualTo(SaveCodec.CurrentFormatVersion));
        }

        [Test]
        public void Codec_RoundTrip_WithoutGpuSection_DecodesNullSnapshot()
        {
            SaveGame game = SampleGame(2, withGpu: false);
            Assert.That(Decode(Encode(game), Compat(), out SaveGame loaded), Is.EqualTo(SaveLoadError.None));
            AssertGameEqual(game, loaded);
        }

        [Test]
        public void Encoding_IsDeterministic()
        {
            Assert.That(Encode(SampleGame(3)), Is.EqualTo(Encode(SampleGame(3))));
        }

        [Test]
        public void FileWriteAndLoad_RoundTrip_ReportsSizes()
        {
            string path = Path.Combine(_dir, "slot1.gksave");
            SaveGame game = SampleGame(4);
            SaveOutcome outcome = SaveCodec.Write(path, game, new SaveOutcome { Reason = SaveReason.Debug });
            Assert.That(outcome.Success, Is.True, outcome.Error);
            Assert.That(outcome.FileBytes, Is.EqualTo(new FileInfo(path).Length));
            Assert.That(outcome.GridBytes, Is.GreaterThan(0));
            Assert.That(outcome.GpuBytes, Is.GreaterThan(0));
            Assert.That(outcome.StrokeBytes, Is.GreaterThan(0));

            SaveReadResult read = SaveCodec.Load(path, Compat(), out SaveGame loaded);
            Assert.That(read.Ok, Is.True, read.Error.ToString());
            Assert.That(loaded.FromBackup, Is.False);
            Assert.That(loaded.FileBytes, Is.EqualTo(outcome.FileBytes));
            SaveGame expected = SampleGame(4);
            expected.Meta.formatVersion = SaveCodec.CurrentFormatVersion; // stamped by Encode
            AssertGameEqual(expected, loaded);
        }

        [Test]
        public void SecondWrite_KeepsPreviousAsBackup_AndCorruptMainFallsBack()
        {
            string path = Path.Combine(_dir, "slot1.gksave");
            SaveGame older = SampleGame(5);
            older.State.day = 2;
            Assert.That(SaveCodec.Write(path, older, new SaveOutcome()).Success, Is.True);
            Assert.That(SaveCodec.Write(path, SampleGame(6), new SaveOutcome()).Success, Is.True);

            byte[] main = File.ReadAllBytes(path);
            main[main.Length / 2] ^= 0x5A;
            File.WriteAllBytes(path, main);

            SaveReadResult read = SaveCodec.Load(path, Compat(), out SaveGame loaded);
            Assert.That(read.Ok, Is.True);
            Assert.That(loaded.FromBackup, Is.True);
            Assert.That(loaded.MainError, Is.EqualTo(SaveLoadError.Corrupt));
            Assert.That(loaded.State.day, Is.EqualTo(2));
        }

        [Test]
        public void Write_ToUnwritablePath_FailsWithMessage_NoThrow()
        {
            string blocker = Path.Combine(_dir, "file");
            File.WriteAllText(blocker, "x");
            SaveOutcome outcome = SaveCodec.Write(Path.Combine(blocker, "slot1.gksave"), SampleGame(7), new SaveOutcome());
            Assert.That(outcome.Success, Is.False);
            Assert.That(outcome.Error, Does.StartWith("Kayıt yazılamadı"));
        }

        // ---------------- refusals (codec level) ----------------

        private static byte[] WithSection(SaveGame game, string id, byte[] data)
        {
            var outcome = new SaveOutcome();
            SaveContainer c = SaveCodec.Encode(game, ref outcome);
            if (data == null)
            {
                c.Remove(id);
            }
            else
            {
                c.Set(id, data);
            }
            return c.ToBytes();
        }

        [TestCase(SaveCodec.MetaId)]
        [TestCase(SaveCodec.StateId)]
        [TestCase(SaveCodec.PitchId)]
        [TestCase(SaveCodec.StrokesId)]
        public void MissingSection_IsRefused(string id)
        {
            Assert.That(Decode(WithSection(SampleGame(8), id, null), Compat(), out SaveGame g),
                Is.EqualTo(SaveLoadError.MissingSection));
            Assert.IsNull(g);
        }

        [Test]
        public void SeasonBlock_AbsentInAnOlderSave_ReadsAsLegacyVersion0()
        {
            // A pre-M.8.5b STAT has no "season" key: it must decode, with version 0
            // (SaveController then restores a legacy, partial season log).
            SaveGame older = SampleGame(10);
            older.State.season = default;
            string json = JsonUtility.ToJson(older.State);
            int at = json.IndexOf(",\"season\":", StringComparison.Ordinal);
            Assert.That(at, Is.GreaterThan(0));
            string legacyJson = json.Substring(0, at) + "}";
            StringAssert.DoesNotContain("season", legacyJson);
            Assert.That(Decode(WithSection(SampleGame(10), SaveCodec.StateId, Encoding.UTF8.GetBytes(legacyJson)), Compat(),
                out SaveGame loaded), Is.EqualTo(SaveLoadError.None));
            Assert.That(loaded.State.season.version, Is.EqualTo(0));
            Assert.That(loaded.State.season.matches == null || loaded.State.season.matches.Count == 0, Is.True);
            Assert.That(loaded.State.day, Is.EqualTo(older.State.day));
        }

        [Test]
        public void SeasonBlock_BadGradeOrVersion_IsInvalidData()
        {
            SaveGame badGrade = SampleGame(11);
            badGrade.State.season.matches[0] = new SaveSeasonMatchDto { day = 2, tier = 1, score = 80f, grade = 9, income = 0 };
            Assert.That(Decode(Encode(badGrade), Compat(), out _), Is.EqualTo(SaveLoadError.InvalidData));

            SaveGame future = SampleGame(11);
            future.State.season.version = SaveSeasonDto.CurrentVersion + 1;
            Assert.That(Decode(Encode(future), Compat(), out _), Is.EqualTo(SaveLoadError.InvalidData));
        }

        [Test]
        public void BrokenJson_And_BadValues_AreInvalidData()
        {
            Assert.That(Decode(WithSection(SampleGame(9), SaveCodec.StateId, Encoding.UTF8.GetBytes("{\"day\": ")), Compat(), out _),
                Is.EqualTo(SaveLoadError.InvalidData));
            Assert.That(Decode(WithSection(SampleGame(9), SaveCodec.MetaId, new byte[] { 0xFF, 0xFE, 0x00 }), Compat(), out _),
                Is.EqualTo(SaveLoadError.InvalidData));

            SaveGame badTool = SampleGame(9);
            badTool.State.selectedTool = 7;
            Assert.That(Decode(Encode(badTool), Compat(), out _), Is.EqualTo(SaveLoadError.InvalidData));

            SaveGame badDay = SampleGame(9);
            badDay.State.day = 0;
            Assert.That(Decode(Encode(badDay), Compat(), out _), Is.EqualTo(SaveLoadError.InvalidData));

            SaveGame badWeather = SampleGame(9);
            badWeather.State.tomorrow.weather = 9;
            Assert.That(Decode(Encode(badWeather), Compat(), out _), Is.EqualTo(SaveLoadError.InvalidData));

            SaveGame noKit = SampleGame(9); // holds the sprinkler (slot 5) without owning one
            noKit.State.sprinklerId = "";
            Assert.That(Decode(Encode(noKit), Compat(), out _), Is.EqualTo(SaveLoadError.InvalidData));

            SaveGame unknownKit = SampleGame(9);
            unknownKit.State.sprinklerId = "Sprinkler_Other";
            Assert.That(Decode(Encode(unknownKit), Compat(), out _), Is.EqualTo(SaveLoadError.InvalidData));
        }

        [Test]
        public void DamagedPayloads_AreInvalidData_NoThrow()
        {
            var rng = new System.Random(10);
            foreach (string id in new[] { SaveCodec.PitchId, SaveCodec.StrokesId, SaveCodec.GpuId })
            {
                var garbage = new byte[257];
                rng.NextBytes(garbage);
                SaveLoadError e = Decode(WithSection(SampleGame(10), id, garbage), Compat(), out SaveGame g);
                Assert.That(e, Is.Not.EqualTo(SaveLoadError.None), id);
                Assert.IsNull(g, id);
            }
        }

        [Test]
        public void OtherStadium_IsStadiumMismatch()
        {
            SaveCompatibility compat = Compat();
            compat.StadiumId = "Stadium_Other";
            Assert.That(Decode(Encode(SampleGame(11)), compat, out _), Is.EqualTo(SaveLoadError.StadiumMismatch));

            compat = Compat();
            compat.GridWidth = W + 2;
            Assert.That(Decode(Encode(SampleGame(11)), compat, out _), Is.EqualTo(SaveLoadError.StadiumMismatch));
        }

        [Test]
        public void UnknownAssetId_IsInvalidData()
        {
            SaveGame game = SampleGame(12);
            game.State.mowerId = "Tool_RideOnMower"; // removed / never shipped
            Assert.That(Decode(Encode(game), Compat(), out _), Is.EqualTo(SaveLoadError.InvalidData));

            game = SampleGame(12);
            game.State.queuedContractId = "Contract_Tier9";
            Assert.That(Decode(Encode(game), Compat(), out _), Is.EqualTo(SaveLoadError.InvalidData));
        }

        [Test]
        public void ShippedRegistry_AcceptsAShippedLoadout()
        {
            var registry = AssetDatabase.LoadAssetAtPath<SaveRegistrySO>(StadiumSceneBuilder.SaveRegistryPath);
            Assert.IsNotNull(registry);
            SaveCompatibility compat = registry.BuildCompatibility();
            SaveGame game = SampleGame(13, withGpu: false);
            game.GridWidth = compat.GridWidth;
            game.GridHeight = compat.GridHeight;
            game.CellSize = compat.CellSize;
            game.Cells = new CellState[compat.GridWidth * compat.GridHeight];
            game.Meta.stadiumId = compat.StadiumId;
            Assert.That(Decode(Encode(game), compat, out SaveGame loaded), Is.EqualTo(SaveLoadError.None));
            Assert.That(registry.FindMower(loaded.State.mowerId), Is.Not.Null);
            Assert.That(registry.FindHose(loaded.State.hoseId), Is.Not.Null);
            Assert.That(registry.FindContract(loaded.State.queuedContractId), Is.Not.Null);
        }

        [Test]
        public void ShippedRegistry_ListsEveryContractAndToolDefinition_WithUniqueNames()
        {
            var registry = AssetDatabase.LoadAssetAtPath<SaveRegistrySO>(StadiumSceneBuilder.SaveRegistryPath);
            Assert.IsNotNull(registry, "Save registry missing — run Greenkeeper/Build Stadium Scene.");
            Assert.IsNotNull(registry.stadium);

            var listed = new List<UnityEngine.Object>();
            listed.AddRange(registry.contracts);
            listed.AddRange(registry.mowers);
            listed.AddRange(registry.liners);
            listed.AddRange(registry.hoses);
            listed.AddRange(registry.repairTools);
            Assert.That(listed, Has.None.Null);
            Assert.That(listed.Select(a => a.name).Distinct().Count(), Is.EqualTo(listed.Count), "Asset names must be unique (they are the save ids).");

            string[] roots = { "Assets/_Project/Data" };
            foreach (string guid in AssetDatabase.FindAssets("t:ContractSO", roots)
                         .Concat(AssetDatabase.FindAssets("t:ToolDefinitionSO", roots)))
            {
                var asset = AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(AssetDatabase.GUIDToAssetPath(guid));
                Assert.That(listed, Has.Member(asset), $"{asset.name} is not in the save registry.");
            }
            foreach (string guid in AssetDatabase.FindAssets("t:LinerToolDefinitionSO", roots)
                         .Concat(AssetDatabase.FindAssets("t:HoseToolDefinitionSO", roots))
                         .Concat(AssetDatabase.FindAssets("t:RepairToolDefinitionSO", roots)))
            {
                var asset = AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(AssetDatabase.GUIDToAssetPath(guid));
                Assert.That(listed, Has.Member(asset), $"{asset.name} is not in the save registry.");
            }
        }
    }
}
