using System;
using System.IO;

namespace Greenkeeper.Core
{
    /// <summary>
    /// Crash-safe file replacement (M.8): the body is written to
    /// "&lt;path&gt;.tmp", flushed to disk, then swapped in with File.Replace,
    /// which keeps the previous file as "&lt;path&gt;.bak". A failure at any
    /// point leaves the existing file untouched and removes the partial temp
    /// file. A stale temp file from a killed process is simply overwritten
    /// and is never read. Pure C#.
    /// </summary>
    public static class AtomicFileWriter
    {
        public const string TempSuffix = ".tmp";
        public const string BackupSuffix = ".bak";

        public static void Write(string path, byte[] bytes)
        {
            Write(path, stream => stream.Write(bytes, 0, bytes.Length));
        }

        /// <summary>Writes through <paramref name="writeBody"/>; an exception from it aborts the write.</summary>
        public static void Write(string path, Action<Stream> writeBody)
        {
            if (string.IsNullOrEmpty(path))
            {
                throw new ArgumentException("Path is empty.", nameof(path));
            }
            string directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            string temp = path + TempSuffix;
            try
            {
                using (var stream = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    writeBody(stream);
                    stream.Flush(true); // on disk before the swap
                }

                if (File.Exists(path))
                {
                    File.Replace(temp, path, path + BackupSuffix, ignoreMetadataErrors: true);
                }
                else
                {
                    File.Move(temp, path);
                }
            }
            catch
            {
                TryDelete(temp);
                throw;
            }
        }

        private static void TryDelete(string file)
        {
            try
            {
                if (File.Exists(file))
                {
                    File.Delete(file);
                }
            }
            catch (IOException)
            {
                // Best effort: a leftover temp file is never read.
            }
            catch (UnauthorizedAccessException)
            {
            }
        }
    }
}
