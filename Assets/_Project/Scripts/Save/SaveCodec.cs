using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using Greenkeeper.Core;
using Greenkeeper.Pitch;
using UnityEngine;

namespace Greenkeeper.Gameplay
{
    /// <summary>
    /// SaveGame ↔ save container (M.8). Sections: META and STAT (JSON, TDD
    /// §9 meta/state), PTCH (pitch.bin, planar RLE), STRK (lossless stroke
    /// record), GPU0 (RT layers, optional), PHOT (season pictures, optional,
    /// M.10d). Holds no Unity objects, so both
    /// directions run on worker threads (JsonUtility is thread-safe for
    /// plain classes). Decoding validates everything before returning, so an
    /// accepted SaveGame can be applied without further failure paths.
    /// </summary>
    public static class SaveCodec
    {
        public const int CurrentFormatVersion = 2;

        /// <summary>Format upgrade chain (TDD §9); each step lifts one version.</summary>
        public static readonly ISaveMigration[] Migrations = { new SaveMigrationV1() };

        /// <summary>More sprinklers or heaps than any game can have = damaged data.</summary>
        private const int MaxPoints = 256;

        public const string MetaId = "META";
        public const string StateId = "STAT";
        public const string PitchId = "PTCH";
        public const string StrokesId = "STRK";
        public const string GpuId = "GPU0";
        public const string PhotosId = "PHOT";

        /// <summary>Encodes a captured game. Fills the size fields of <paramref name="outcome"/>.</summary>
        public static SaveContainer Encode(SaveGame game, ref SaveOutcome outcome)
        {
            var container = new SaveContainer(CurrentFormatVersion);
            game.Meta.formatVersion = CurrentFormatVersion;
            byte[] meta = Json(game.Meta);
            byte[] state = Json(game.State);
            byte[] pitch = PitchGridSerializer.Serialize(game.Cells, game.GridWidth, game.GridHeight, game.CellSize);
            byte[] strokes = LineStrokeCodec.Encode(game.Strokes);
            container.Set(MetaId, meta);
            container.Set(StateId, state);
            container.Set(PitchId, pitch);
            container.Set(StrokesId, strokes);
            outcome.StateBytes = meta.Length + state.Length;
            outcome.GridBytes = pitch.Length;
            outcome.StrokeBytes = strokes.Length;
            if (game.Gpu != null)
            {
                PitchGpuSnapshotIO.Compact(game.Gpu);
                byte[] gpu = GpuSnapshotCodec.Encode(game.Gpu);
                container.Set(GpuId, gpu);
                outcome.GpuBytes = gpu.Length;
                outcome.IncludedGrassDetail = game.Gpu.Get(GpuLayer.GrassHeight) != null;
            }
            if (game.Photos != null && game.Photos.Count > 0)
            {
                container.Set(PhotosId, SeasonPhotoCodec.Encode(game.Photos));
            }
            return container;
        }

        /// <summary>
        /// Full decode + validation against what this build can load
        /// (<paramref name="compat"/> may be null in tests: no asset check).
        /// </summary>
        public static SaveLoadError TryDecode(SaveContainer container, SaveCompatibility compat, out SaveGame game)
        {
            game = null;
            if (!container.TryGet(MetaId, out byte[] metaBytes) || !container.TryGet(StateId, out byte[] stateBytes) ||
                !container.TryGet(PitchId, out byte[] pitchBytes) || !container.TryGet(StrokesId, out byte[] strokeBytes))
            {
                return SaveLoadError.MissingSection;
            }

            SaveMetaDto meta;
            SaveStateDto state;
            try
            {
                meta = JsonUtility.FromJson<SaveMetaDto>(Encoding.UTF8.GetString(metaBytes));
                state = JsonUtility.FromJson<SaveStateDto>(Encoding.UTF8.GetString(stateBytes));
            }
            catch (Exception)
            {
                return SaveLoadError.InvalidData;
            }
            if (meta == null || state == null || state.day < 1 || state.selectedTool < 0 || state.selectedTool > 4 ||
                (state.selectedTool == 4 && string.IsNullOrEmpty(state.sprinklerId)) ||
                !SeasonValid(state.season) || !PlanValid(state.today) || !PlanValid(state.tomorrow) ||
                !PointsValid(state.moleHeaps) || !PointsValid(state.sprinklers))
            {
                return SaveLoadError.InvalidData;
            }

            if (!PitchGridSerializer.TryDecode(pitchBytes, out int width, out int height, out float cellSize,
                    out CellState[] cells, out SaveLoadError gridError))
            {
                return gridError;
            }
            if (!LineStrokeCodec.TryDecode(strokeBytes, out List<LineStroke> strokes))
            {
                return SaveLoadError.InvalidData;
            }
            PitchGpuSnapshot gpu = null;
            if (container.TryGet(GpuId, out byte[] gpuBytes) && !GpuSnapshotCodec.TryDecode(gpuBytes, out gpu))
            {
                return SaveLoadError.InvalidData;
            }

            if (compat != null)
            {
                if (meta.stadiumId != compat.StadiumId || width != compat.GridWidth || height != compat.GridHeight ||
                    Math.Abs(cellSize - compat.CellSize) > 1e-6f)
                {
                    return SaveLoadError.StadiumMismatch;
                }
                if (!Known(compat, state.mowerId) || !Known(compat, state.linerId) || !Known(compat, state.hoseId) ||
                    !Known(compat, state.repairId) ||
                    (!string.IsNullOrEmpty(state.sprinklerId) && !Known(compat, state.sprinklerId)) ||
                    (state.hasContract && !Known(compat, state.contractId)) ||
                    (!string.IsNullOrEmpty(state.queuedContractId) && !Known(compat, state.queuedContractId)))
                {
                    return SaveLoadError.InvalidData;
                }
            }

            game = new SaveGame
            {
                Meta = meta,
                State = state,
                GridWidth = width,
                GridHeight = height,
                CellSize = cellSize,
                Cells = cells,
                Strokes = strokes,
                Gpu = gpu,
                Photos = container.TryGet(PhotosId, out byte[] photoBytes)
                    ? SeasonPhotoCodec.Decode(photoBytes)
                    : new List<SeasonPhoto>()
            };
            return SaveLoadError.None;
        }

        /// <summary>
        /// Reads, verifies, migrates and fully decodes the slot, falling back
        /// to the backup when the main file is damaged. Never throws.
        /// </summary>
        public static SaveReadResult Load(string path, SaveCompatibility compat, out SaveGame game)
        {
            var watch = Stopwatch.StartNew();
            SaveGame decoded = null;
            SaveReadResult result = SaveSlotStore.Read(path, CurrentFormatVersion, Migrations,
                container => TryDecode(container, compat, out decoded));
            watch.Stop();
            game = result.Ok ? decoded : null;
            if (game != null)
            {
                game.FromBackup = result.FromBackup;
                game.MainError = result.MainError;
                game.SourceVersion = result.SourceVersion;
                game.DecodeMs = watch.Elapsed.TotalMilliseconds;
                try
                {
                    game.FileBytes = new FileInfo(result.FromBackup ? path + AtomicFileWriter.BackupSuffix : path).Length;
                }
                catch (Exception)
                {
                    game.FileBytes = 0;
                }
            }
            return result;
        }

        /// <summary>
        /// Writes the slot atomically. Worker-thread safe. Returns the outcome
        /// (sizes, write time, or a player-facing error).
        /// </summary>
        public static SaveOutcome Write(string path, SaveGame game, SaveOutcome outcome)
        {
            var watch = Stopwatch.StartNew();
            try
            {
                SaveContainer container = Encode(game, ref outcome);
                byte[] bytes = container.ToBytes();
                AtomicFileWriter.Write(path, bytes);
                outcome.FileBytes = bytes.Length;
                outcome.Success = true;
                outcome.Error = "";
            }
            catch (Exception e)
            {
                outcome.Success = false;
                outcome.Error = "Kayıt yazılamadı: " + e.Message;
            }
            watch.Stop();
            outcome.WriteMs = watch.Elapsed.TotalMilliseconds;
            return outcome;
        }

        private static bool Known(SaveCompatibility compat, string id) =>
            !string.IsNullOrEmpty(id) && compat.KnownAssetIds != null && compat.KnownAssetIds.Contains(id);

        private static bool PlanValid(in SaveDayPlanDto plan) =>
            plan.day >= 0 && Enum.IsDefined(typeof(WeatherKind), plan.weather) && Enum.IsDefined(typeof(DayEventKind), plan.dayEvent);

        private static bool PointsValid(List<SavePointDto> points)
        {
            if (points == null)
            {
                return true;
            }
            foreach (SavePointDto p in points)
            {
                if (float.IsNaN(p.x) || float.IsInfinity(p.x) || float.IsNaN(p.z) || float.IsInfinity(p.z))
                {
                    return false;
                }
            }
            return points.Count <= MaxPoints;
        }

        /// <summary>M.8.5b season block: a known version and grades inside the enum (absent block = version 0, valid).</summary>
        private static bool SeasonValid(in SaveSeasonDto season)
        {
            if (season.version < 0 || season.version > SaveSeasonDto.CurrentVersion)
            {
                return false;
            }
            if (season.matches == null)
            {
                return true;
            }
            foreach (SaveSeasonMatchDto m in season.matches)
            {
                if (m.grade < (int)InspectionGrade.APlus || m.grade > (int)InspectionGrade.F)
                {
                    return false;
                }
            }
            return true;
        }

        private static byte[] Json(object dto) => Encoding.UTF8.GetBytes(JsonUtility.ToJson(dto));
    }
}
