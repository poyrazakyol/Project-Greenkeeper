using System;
using System.Collections.Generic;
using Greenkeeper.Core;
using Greenkeeper.Pitch;
using UnityEngine;

namespace Greenkeeper.Gameplay
{
    /// <summary>
    /// META section (M.8, TDD §9 meta.json): what the main menu shows without
    /// decoding the rest. JsonUtility DTO — field names are the file format.
    /// </summary>
    [Serializable]
    public sealed class SaveMetaDto
    {
        public int formatVersion;
        public string gameVersion;
        public string savedAtUtc;
        public string reason;
        public int day;
        public float time01;
        public int balance;
        public int tier;
        public string clubName;
        public float playSeconds;
        public string stadiumId;
    }

    /// <summary>Last match report, mirrored so a refactor of the Core struct cannot silently change the file.</summary>
    [Serializable]
    public struct SaveMatchReportDto
    {
        public int day;
        public int divotCount;
        public int damagedCellCount;
        public int baldCellCount;
        public float addedDamageAvg;
        public float wetBoostAvg;
        public float longGrassBoostAvg;
        public float baldRatio;

        public static SaveMatchReportDto From(MatchDamageReport r) => new SaveMatchReportDto
        {
            day = r.Day, divotCount = r.DivotCount, damagedCellCount = r.DamagedCellCount,
            baldCellCount = r.BaldCellCount, addedDamageAvg = r.AddedDamageAvg, wetBoostAvg = r.WetBoostAvg,
            longGrassBoostAvg = r.LongGrassBoostAvg, baldRatio = r.BaldRatio
        };

        public MatchDamageReport ToReport() => new MatchDamageReport
        {
            Day = day, DivotCount = divotCount, DamagedCellCount = damagedCellCount,
            BaldCellCount = baldCellCount, AddedDamageAvg = addedDamageAvg, WetBoostAvg = wetBoostAvg,
            LongGrassBoostAvg = longGrassBoostAvg, BaldRatio = baldRatio
        };
    }

    /// <summary>
    /// STAT section (M.8, TDD §9 state.json): everything except the grid,
    /// the strokes and the GPU layers. Assets are referenced by name
    /// (SaveRegistrySO). The calendar is not stored: it follows from the
    /// contract and its start day.
    /// </summary>
    [Serializable]
    public sealed class SaveStateDto
    {
        // Time
        public int day;
        public float time01;
        public int timeScaleIndex;

        // Contract (+ promotion offer waiting for running time)
        public bool hasContract;
        public string contractId;
        public int contractStartDay;
        public bool contractIsPromotion;
        public string queuedContractId;
        public bool queuedIsPromotion;

        // Economy ledger
        public int balance;
        public int streak;
        public int ownedMask;
        public bool promotionQueued;

        // Tools
        public string mowerId;
        public string linerId;
        public string hoseId;
        public string repairId;
        public int selectedTool;
        public int mowerHeightStep;
        public float basketFillL;
        public int hosePressureStep;

        // Player
        public Vector3 playerPosition;
        public float playerYawDeg;
        public float cameraPitchDeg;

        // Match
        public bool hasPlayedMatch;
        public SaveMatchReportDto lastMatch;

        // In-day continuity
        public float tickTimer;
        public float evaporationDebt;
        /// <summary>Repair HUD baseline; −1 = take a fresh one (day-end saves).</summary>
        public int repairReferenceBaldCells;
        public bool mowCelebrationFired;

        // Season (M.8.5b). Absent in older saves → version 0 = legacy.
        public SaveSeasonDto season;
    }

    /// <summary>One season-log match (M.8.5b), mirrored from the Core struct.</summary>
    [Serializable]
    public struct SaveSeasonMatchDto
    {
        public int day;
        public int tier;
        public float score;
        public int grade;
        public int income;

        public static SaveSeasonMatchDto From(SeasonMatchEntry m) => new SaveSeasonMatchDto
        {
            day = m.Day,
            tier = m.Tier,
            score = m.Score,
            grade = (int)m.Grade,
            income = m.Income
        };

        public SeasonMatchEntry ToEntry() => new SeasonMatchEntry
        {
            Day = day,
            Tier = tier,
            Score = score,
            Grade = (InspectionGrade)grade,
            Income = income
        };
    }

    /// <summary>
    /// Season log (M.8.5b) inside STAT. Format version unchanged: a save
    /// without this block reads <see cref="version"/> 0 and loads as a
    /// legacy season (empty, partial log; closed silently if already over).
    /// </summary>
    [Serializable]
    public struct SaveSeasonDto
    {
        public const int CurrentVersion = 1;

        public int version;
        public List<SaveSeasonMatchDto> matches;
        public int promotionDay;
        public bool completed;
        public int completedDay;
        public bool screenPending;
        public bool partialLog;
    }

    /// <summary>A decoded save, ready to apply (M.8). Built off the main thread; holds no Unity objects.</summary>
    public sealed class SaveGame
    {
        public SaveMetaDto Meta;
        public SaveStateDto State;
        public int GridWidth;
        public int GridHeight;
        public float CellSize;
        public CellState[] Cells;
        public List<LineStroke> Strokes;
        /// <summary>Saved GPU layers; null if the section is absent (grid rebuild only).</summary>
        public PitchGpuSnapshot Gpu;

        // Load diagnostics (SaveHud)
        public bool FromBackup;
        public SaveLoadError MainError;
        public int SourceVersion;
        public long FileBytes;
        public double DecodeMs;
    }
}
