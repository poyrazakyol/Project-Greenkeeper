using System;
using System.Collections.Generic;
using System.IO;

namespace Greenkeeper.Core
{
    /// <summary>
    /// One format step: upgrades a container written at <see cref="FromVersion"/>
    /// to FromVersion + 1 in place (TDD §9 "migration fonksiyon zinciri").
    /// </summary>
    public interface ISaveMigration
    {
        int FromVersion { get; }
        void Apply(SaveContainer container);
    }

    /// <summary>Outcome of reading the slot (M.8).</summary>
    public struct SaveReadResult
    {
        public SaveLoadError Error;
        public SaveContainer Container;
        /// <summary>The main file failed and the previous save (".bak") was used.</summary>
        public bool FromBackup;
        /// <summary>Why the main file was rejected when the backup was used.</summary>
        public SaveLoadError MainError;
        /// <summary>Format version found in the file, before migration.</summary>
        public int SourceVersion;
        public bool Ok => Error == SaveLoadError.None;
    }

    /// <summary>
    /// Reads the single save slot with version policy and backup fallback
    /// (M.8). Never throws for bad files: a newer format is refused
    /// (TooNew), an older one runs the migration chain, a damaged main file
    /// falls back to the ".bak" the atomic writer keeps. Pure C#.
    /// </summary>
    public static class SaveSlotStore
    {
        /// <summary>
        /// Reads <paramref name="path"/>; <paramref name="validate"/> (optional)
        /// fully decodes a candidate so that data errors also trigger the
        /// backup fallback. It must not throw; exceptions count as InvalidData.
        /// </summary>
        public static SaveReadResult Read(string path, int currentVersion,
            IReadOnlyList<ISaveMigration> migrations, Func<SaveContainer, SaveLoadError> validate = null)
        {
            SaveReadResult main = ReadCandidate(path, currentVersion, migrations, validate);
            if (main.Ok || !IsRecoverable(main.Error))
            {
                return main;
            }
            SaveReadResult backup = ReadCandidate(path + AtomicFileWriter.BackupSuffix, currentVersion, migrations, validate);
            if (!backup.Ok)
            {
                return main;
            }
            backup.FromBackup = true;
            backup.MainError = main.Error;
            return backup;
        }

        public static bool Exists(string path) => File.Exists(path) || File.Exists(path + AtomicFileWriter.BackupSuffix);

        /// <summary>Applies the chain until <paramref name="targetVersion"/>; NoMigration if a step is missing.</summary>
        public static SaveLoadError Upgrade(SaveContainer container, int targetVersion, IReadOnlyList<ISaveMigration> migrations)
        {
            if (container.FormatVersion > targetVersion)
            {
                return SaveLoadError.TooNew;
            }
            while (container.FormatVersion < targetVersion)
            {
                ISaveMigration step = Find(migrations, container.FormatVersion);
                if (step == null)
                {
                    return SaveLoadError.NoMigration;
                }
                try
                {
                    step.Apply(container);
                }
                catch (Exception)
                {
                    return SaveLoadError.InvalidData;
                }
                container.FormatVersion = step.FromVersion + 1;
            }
            return SaveLoadError.None;
        }

        private static SaveReadResult ReadCandidate(string path, int currentVersion,
            IReadOnlyList<ISaveMigration> migrations, Func<SaveContainer, SaveLoadError> validate)
        {
            var result = new SaveReadResult();
            byte[] bytes;
            try
            {
                if (!File.Exists(path))
                {
                    result.Error = SaveLoadError.NotFound;
                    return result;
                }
                bytes = File.ReadAllBytes(path);
            }
            catch (Exception)
            {
                result.Error = SaveLoadError.IoError;
                return result;
            }

            result.Error = SaveContainer.TryParse(bytes, out SaveContainer container);
            if (!result.Ok)
            {
                return result;
            }
            result.SourceVersion = container.FormatVersion;
            result.Error = Upgrade(container, currentVersion, migrations);
            if (!result.Ok)
            {
                return result;
            }
            if (validate != null)
            {
                try
                {
                    result.Error = validate(container);
                }
                catch (Exception)
                {
                    result.Error = SaveLoadError.InvalidData;
                }
                if (!result.Ok)
                {
                    return result;
                }
            }
            result.Container = container;
            return result;
        }

        private static bool IsRecoverable(SaveLoadError error)
        {
            return error == SaveLoadError.Corrupt || error == SaveLoadError.IoError ||
                   error == SaveLoadError.InvalidData || error == SaveLoadError.MissingSection;
        }

        private static ISaveMigration Find(IReadOnlyList<ISaveMigration> migrations, int fromVersion)
        {
            if (migrations == null)
            {
                return null;
            }
            for (int i = 0; i < migrations.Count; i++)
            {
                if (migrations[i] != null && migrations[i].FromVersion == fromVersion)
                {
                    return migrations[i];
                }
            }
            return null;
        }

        /// <summary>Player-facing Turkish message for an error (main menu / pause menu).</summary>
        public static string Describe(SaveLoadError error)
        {
            switch (error)
            {
                case SaveLoadError.None: return "";
                case SaveLoadError.NotFound: return "Kayıt bulunamadı.";
                case SaveLoadError.IoError: return "Kayıt dosyası okunamadı.";
                case SaveLoadError.TooNew: return "Kayıt oyunun daha yeni bir sürümüyle oluşturulmuş; bu sürüm açamıyor.";
                case SaveLoadError.NoMigration: return "Kayıt çok eski bir sürüme ait; dönüştürülemiyor.";
                case SaveLoadError.StadiumMismatch: return "Kayıt bu stadyumla uyuşmuyor.";
                default: return "Kayıt dosyası bozuk; açılamıyor.";
            }
        }
    }
}
