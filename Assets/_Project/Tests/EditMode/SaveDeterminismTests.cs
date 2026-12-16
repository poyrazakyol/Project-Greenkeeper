using System.Collections.Generic;
using System.Linq;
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
    /// M.8a: a save/load in the middle of a career must not change its
    /// future. The same four days (mowing, lines, a match on day 3, a
    /// partial repair on day 4, inspection + match income every day, the
    /// real night pipeline) are played once without interruption and once
    /// with a save after night 2 that is encoded to bytes, decoded into
    /// FRESH objects and continued. Grid bytes, strokes, ledger, tool
    /// runtime state and every inspection score must be identical.
    /// Runs the shipped assets and the same pure code as the scene
    /// (NightPipeline, PitchInspection, MatchDamageGenerator, EconomyLedger).
    /// </summary>
    public class SaveDeterminismTests
    {
        private const float Dt = 1f / 60f;
        private const int MatchDay = 3;
        private const int Days = 4;
        private const int SaveAfterNight = 2;

        private StadiumDefinitionSO _stadium;
        private GrassGrowthProfileSO _growth;
        private MatchDamageProfileSO _matchProfile;
        private ToolDefinitionSO _mowerDef;
        private LinerToolDefinitionSO _linerDef;
        private RepairToolDefinitionSO _forkDef;
        private ContractSO _contract;
        private InspectionStandard _standard;
        private IdealLine[] _ideal;
        private LineScoreParams _lineParams;

        /// <summary>Everything a career carries from day to day (what the save must hold).</summary>
        private sealed class Career
        {
            public PitchGrid Grid;
            public bool[] Mask;
            public MowerTool Mower;
            public LinerTool Liner;
            public RepairTool Fork;
            public EconomyLedger Ledger;
            public int Day = 1;
            public readonly List<InspectionScores> Scores = new List<InspectionScores>();
            public readonly List<DayReport> Nights = new List<DayReport>();
        }

        [OneTimeSetUp]
        public void LoadAssets()
        {
            _stadium = AssetDatabase.LoadAssetAtPath<StadiumDefinitionSO>("Assets/_Project/Data/Stadium_Default.asset");
            _growth = AssetDatabase.LoadAssetAtPath<GrassGrowthProfileSO>(StadiumSceneBuilder.GrowthProfileAssetPath);
            _matchProfile = AssetDatabase.LoadAssetAtPath<MatchDamageProfileSO>(StadiumSceneBuilder.MatchDamageProfilePath);
            _mowerDef = AssetDatabase.LoadAssetAtPath<ToolDefinitionSO>(StadiumSceneBuilder.MowerDefinitionAssetPath);
            _linerDef = AssetDatabase.LoadAssetAtPath<LinerToolDefinitionSO>(StadiumSceneBuilder.LinerDefinitionAssetPath);
            _forkDef = AssetDatabase.LoadAssetAtPath<RepairToolDefinitionSO>(StadiumSceneBuilder.RepairDefinitionPath);
            _contract = AssetDatabase.LoadAssetAtPath<ContractSO>(StadiumSceneBuilder.ContractTier1Path);
            Assert.IsNotNull(_stadium);
            Assert.IsNotNull(_growth);
            Assert.IsNotNull(_matchProfile);
            Assert.IsNotNull(_mowerDef);
            Assert.IsNotNull(_linerDef);
            Assert.IsNotNull(_forkDef);
            Assert.IsNotNull(_contract);
            _standard = _contract.league.ToStandard();

            // Halfway line + centre circle + one penalty box keep the run quick.
            _ideal = LineGeometry.Generate(_stadium.pitchLengthM, _stadium.pitchWidthM, 0.25f)
                .Where(l => l.Type == LineElementType.HalfwayLine || l.Type == LineElementType.CenterCircle)
                .ToArray();
            _lineParams = new LineScoreParams
            {
                MaxAssociationM = 1f,
                CoverageThresholdM = 0.15f,
                CoverageSampleSpacingM = 0.25f
            };
        }

        private Career NewCareer()
        {
            var c = new Career
            {
                Grid = PitchGrid.CreateCentered(_stadium, Allocator.Persistent),
                Mower = new MowerTool(_mowerDef),
                Liner = new LinerTool(_linerDef),
                Fork = new RepairTool(_forkDef),
                Ledger = new EconomyLedger()
            };
            PitchGridInitializer.Initialize(c.Grid, _stadium.ToInitParams());
            c.Mask = PitchInspection.BuildPitchMask(c.Grid, _stadium.pitchLengthM, _stadium.pitchWidthM);
            return c;
        }

        // ---------------- one day ----------------

        private void PlayDay(Career c)
        {
            int day = c.Day;
            // Daytime work.
            if (day == 1 || day == 2 || day == 4)
            {
                Mow(c, day);
            }
            if (day == 1)
            {
                InspectionTestUtil.PaintAll(c.Liner, c.Grid, _ideal, 0.05f);
            }
            if (day == 4)
            {
                RepairWorst(c, 240);
            }

            // Pipeline step 0: inspection; 0b: match; 1: night; 2: economy.
            InspectionScores scores = PitchInspection.Evaluate(c.Grid, c.Mask, c.Liner.Strokes, _ideal, _lineParams, _standard);
            c.Scores.Add(scores);
            bool matchDay = day == MatchDay;
            if (matchDay)
            {
                MatchDamageGenerator.Apply(c.Grid, c.Mask, _matchProfile.ToParams(_stadium),
                    MatchDamageGenerator.MatchSeed((uint)_stadium.initialStateSeed, day));
            }
            DayEndParams growth = _growth.ToParams();
            growth.PaintFadePerDay = _growth.paintFadePerDay * Mathf.Clamp01(c.Liner.LinerDefinition.paintFadeMultiplier);
            c.Nights.Add(NightPipeline.Run(c.Grid.Cells, c.Grid.Width, c.Grid.Height, _growth.ToErosionParams(), growth,
                (uint)_stadium.initialStateSeed, day));
            if (matchDay)
            {
                c.Ledger.SettleMatch(scores.Grade, _contract.baseMatchFee, _contract.gradeMultipliers,
                    _contract.promotionMinGrade, _contract.promotionMatchesRequired, _contract.nextContract != null);
            }
            c.Day++;
        }

        /// <summary>Stripes across the centre, direction alternating by day; the basket is emptied per pass.</summary>
        private static void Mow(Career c, int day)
        {
            float sign = day % 2 == 0 ? -1f : 1f;
            for (int pass = 0; pass < 6; pass++)
            {
                float z = -6f + pass * 0.5f + (day == 4 ? 0.25f : 0f);
                var forward = new Vector3(sign, 0f, 0f);
                for (float t = -15f; t <= 15f; t += 0.08f)
                {
                    var player = new Vector3(t * sign, 0f, z);
                    c.Mower.OnUseHeld(new ToolContext(player, forward, new Ray(player + Vector3.up, forward), c.Grid, _ => { }), Dt);
                }
                c.Mower.OnUseReleased(default);
                // Leave the last pass's clippings in the basket: runtime state the save must carry.
                if (pass < 5)
                {
                    while (!c.Mower.TickEmptyHold(0.5f) && c.Mower.BasketFillL > 0f)
                    {
                    }
                }
            }
        }

        private static void RepairWorst(Career c, int frames)
        {
            int worst = -1;
            int worstDamage = 0;
            for (int i = 0; i < c.Grid.CellCount; i++)
            {
                if (c.Mask[i] && c.Grid.Cells[i].Damage > worstDamage)
                {
                    worstDamage = c.Grid.Cells[i].Damage;
                    worst = i;
                }
            }
            Assert.That(worst, Is.GreaterThanOrEqualTo(0), "The match must leave damage to repair.");
            Vector3 target = c.Grid.CellToWorldCenter(worst % c.Grid.Width, worst / c.Grid.Width);
            var origin = new Vector3(target.x, 1.6f, target.z);
            var ctx = new ToolContext(origin, Vector3.forward, new Ray(origin, Vector3.down), c.Grid, _ => { });
            for (int f = 0; f < frames; f++)
            {
                c.Fork.OnUseHeld(ctx, Dt);
            }
            c.Fork.OnUseReleased(ctx);
        }

        // ---------------- save → bytes → fresh career ----------------

        private Career SaveAndReload(Career c)
        {
            var game = new SaveGame
            {
                Meta = new SaveMetaDto { day = c.Day, stadiumId = _stadium.name },
                State = new SaveStateDto
                {
                    day = c.Day,
                    balance = c.Ledger.Balance,
                    streak = c.Ledger.Streak,
                    ownedMask = c.Ledger.OwnedMask,
                    mowerId = _mowerDef.name,
                    linerId = _linerDef.name,
                    hoseId = "hose",
                    repairId = _forkDef.name,
                    mowerHeightStep = c.Mower.HeightStepIndex,
                    basketFillL = c.Mower.BasketFillL
                },
                GridWidth = c.Grid.Width,
                GridHeight = c.Grid.Height,
                CellSize = c.Grid.CellSize,
                Cells = c.Grid.Cells.ToArray(),
                Strokes = c.Liner.Strokes.ToList()
            };
            var outcome = new SaveOutcome();
            byte[] bytes = SaveCodec.Encode(game, ref outcome).ToBytes();

            Assert.That(SaveContainer.TryParse(bytes, out SaveContainer container), Is.EqualTo(SaveLoadError.None));
            Assert.That(SaveCodec.TryDecode(container, null, out SaveGame loaded), Is.EqualTo(SaveLoadError.None));

            Career r = NewCareer();
            Assert.That(PitchGridSerializer.TryDeserialize(PitchGridSerializer.Serialize(loaded.Cells, loaded.GridWidth,
                loaded.GridHeight, loaded.CellSize), r.Grid), Is.EqualTo(SaveLoadError.None));
            r.Liner.RestoreStrokes(loaded.Strokes);
            r.Ledger.Restore(loaded.State.balance, loaded.State.streak, loaded.State.ownedMask);
            r.Mower.RestoreRuntime(loaded.State.mowerHeightStep, loaded.State.basketFillL);
            r.Day = loaded.State.day;
            return r;
        }

        [Test]
        public void SaveAfterNightTwo_ThenContinue_MatchesUninterruptedPlay()
        {
            Career straight = NewCareer();
            Career first = NewCareer();
            Career resumed = null;
            try
            {
                for (int d = 0; d < Days; d++)
                {
                    PlayDay(straight);
                }

                for (int d = 0; d < SaveAfterNight; d++)
                {
                    PlayDay(first);
                }
                resumed = SaveAndReload(first);
                for (int d = SaveAfterNight; d < Days; d++)
                {
                    PlayDay(resumed);
                }

                Assert.That(resumed.Day, Is.EqualTo(straight.Day));
                Assert.That(PitchGridSerializer.FieldBytes(resumed.Grid.Cells.ToArray()),
                    Is.EqualTo(PitchGridSerializer.FieldBytes(straight.Grid.Cells.ToArray())), "Grid bytes diverged.");
                Assert.That(resumed.Ledger.Balance, Is.EqualTo(straight.Ledger.Balance));
                Assert.That(resumed.Ledger.Streak, Is.EqualTo(straight.Ledger.Streak));
                Assert.That(resumed.Mower.BasketFillL, Is.EqualTo(straight.Mower.BasketFillL));
                Assert.That(LineStrokeCodec.Encode(resumed.Liner.Strokes.ToList()),
                    Is.EqualTo(LineStrokeCodec.Encode(straight.Liner.Strokes.ToList())), "Strokes diverged.");

                // Inspection + nights after the load equal the uninterrupted ones.
                for (int k = 0; k < Days - SaveAfterNight; k++)
                {
                    InspectionScores a = straight.Scores[SaveAfterNight + k];
                    InspectionScores b = resumed.Scores[k];
                    Assert.That(b.Total, Is.EqualTo(a.Total), $"Day {SaveAfterNight + k + 1} total");
                    Assert.That(b.Grade, Is.EqualTo(a.Grade));
                    Assert.That(b.Lines, Is.EqualTo(a.Lines));
                    Assert.That(b.Damage, Is.EqualTo(a.Damage));
                    Assert.That(b.GrassHeight, Is.EqualTo(a.GrassHeight));
                    Assert.That(b.Moisture, Is.EqualTo(a.Moisture));
                    Assert.That(resumed.Nights[k].ErodedCellCount, Is.EqualTo(straight.Nights[SaveAfterNight + k].ErodedCellCount));
                }

                // The scenario must actually exercise what it claims.
                Assert.That(straight.Ledger.Balance, Is.GreaterThan(0), "Match income expected.");
                Assert.That(straight.Liner.Strokes.Count, Is.GreaterThan(0));
                Assert.That(straight.Mower.BasketFillL, Is.GreaterThan(0f));
            }
            finally
            {
                straight.Grid.Dispose();
                first.Grid.Dispose();
                resumed?.Grid.Dispose();
            }
        }

        [Test]
        public void NightPipeline_IsDeterministic_AndMatchesTheSeparateSteps()
        {
            Career a = NewCareer();
            Career b = NewCareer();
            try
            {
                DayEndParams growth = _growth.ToParams();
                DayReport ra = NightPipeline.Run(a.Grid.Cells, a.Grid.Width, a.Grid.Height, _growth.ToErosionParams(), growth,
                    (uint)_stadium.initialStateSeed, 5);

                // The steps DayEndController ran before M.8, by hand.
                uint seed = NightPipeline.CombineSeed((uint)_stadium.initialStateSeed, 5u);
                ErosionReport e = PitchNeglectErosion.Apply(b.Grid.Cells, b.Grid.Width, b.Grid.Height,
                    _growth.ToErosionParams(), seed ^ 0x7F4A7C15u);
                DayReport rb = PitchDayEndSimulation.Run(b.Grid.Cells, growth, seed);

                Assert.That(PitchGridSerializer.FieldBytes(a.Grid.Cells.ToArray()),
                    Is.EqualTo(PitchGridSerializer.FieldBytes(b.Grid.Cells.ToArray())));
                Assert.That(ra.ErodedCellCount, Is.EqualTo(e.ErodedCellCount));
                Assert.That(ra.Day, Is.EqualTo(5));
            }
            finally
            {
                a.Grid.Dispose();
                b.Grid.Dispose();
            }
        }
    }
}
