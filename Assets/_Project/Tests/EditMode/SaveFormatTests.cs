using System;
using System.Collections.Generic;
using System.IO;
using Greenkeeper.Core;
using Greenkeeper.Pitch;
using NUnit.Framework;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;

namespace Greenkeeper.Tests
{
    /// <summary>
    /// M.8 save format below the game layer: container checksums, RLE, the
    /// byte-exact pitch.bin round trip, stroke records, atomic replacement
    /// and the slot policy (version, migration, backup fallback). Every bad
    /// input must come back as an error code — never an exception.
    /// </summary>
    public class SaveFormatTests
    {
        private string _dir;

        [SetUp]
        public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "gk_save_tests_" + Guid.NewGuid().ToString("N"));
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

        // ---------- container ----------

        private static SaveContainer SampleContainer(int version = 1)
        {
            var c = new SaveContainer(version);
            c.Set("META", new byte[] { 1, 2, 3 });
            c.Set("BLOB", new byte[1000]);
            c.Set("EMPT", new byte[0]);
            return c;
        }

        [Test]
        public void Container_RoundTrips()
        {
            byte[] bytes = SampleContainer().ToBytes();
            Assert.AreEqual(SaveLoadError.None, SaveContainer.TryParse(bytes, out SaveContainer parsed));
            Assert.AreEqual(1, parsed.FormatVersion);
            Assert.AreEqual(3, parsed.Sections.Count);
            Assert.IsTrue(parsed.TryGet("META", out byte[] meta));
            CollectionAssert.AreEqual(new byte[] { 1, 2, 3 }, meta);
            Assert.IsTrue(parsed.TryGet("EMPT", out byte[] empty));
            Assert.AreEqual(0, empty.Length);
        }

        [Test]
        public void Container_EveryTruncation_IsCorrupt()
        {
            byte[] bytes = SampleContainer().ToBytes();
            for (int length = 0; length < bytes.Length; length += 7)
            {
                var cut = new byte[length];
                Array.Copy(bytes, cut, length);
                Assert.AreEqual(SaveLoadError.Corrupt, SaveContainer.TryParse(cut, out _), "length " + length);
            }
        }

        [Test]
        public void Container_EverySingleByteFlip_IsCorrupt()
        {
            byte[] bytes = SampleContainer().ToBytes();
            for (int i = 0; i < bytes.Length; i++)
            {
                var flipped = (byte[])bytes.Clone();
                flipped[i] ^= 0x01;
                Assert.AreEqual(SaveLoadError.Corrupt, SaveContainer.TryParse(flipped, out _), "byte " + i);
            }
        }

        [Test]
        public void Container_WrongMagic_And_Garbage_AreCorrupt()
        {
            var random = new System.Random(1);
            var garbage = new byte[512];
            random.NextBytes(garbage);
            Assert.AreEqual(SaveLoadError.Corrupt, SaveContainer.TryParse(garbage, out _));
            Assert.AreEqual(SaveLoadError.Corrupt, SaveContainer.TryParse(null, out _));
            byte[] bytes = SampleContainer().ToBytes();
            bytes[0] = (byte)'X';
            Assert.AreEqual(SaveLoadError.Corrupt, SaveContainer.TryParse(bytes, out _));
        }

        // ---------- RLE / pitch.bin / strokes ----------

        [Test]
        public void Rle_RoundTrips_EdgeCases()
        {
            var random = new System.Random(3);
            var cases = new List<byte[]> { new byte[0], new byte[] { 7 }, new byte[] { 7, 7 }, new byte[300], new byte[129], new byte[131] };
            var noisy = new byte[5000];
            random.NextBytes(noisy);
            cases.Add(noisy);
            var mixed = new byte[4000];
            for (int i = 0; i < mixed.Length; i++)
            {
                mixed[i] = (i / 37) % 3 == 0 ? (byte)random.Next(256) : (byte)(i / 200);
            }
            cases.Add(mixed);
            foreach (byte[] source in cases)
            {
                CollectionAssert.AreEqual(source, ByteRle.Decode(ByteRle.Encode(source), source.Length), "length " + source.Length);
            }
        }

        [Test]
        public void Rle_MalformedInput_Throws_InvalidData()
        {
            Assert.Throws<InvalidDataException>(() => ByteRle.Decode(new byte[] { 5, 1 }, 6));
            Assert.Throws<InvalidDataException>(() => ByteRle.Decode(new byte[] { 200 }, 75));
            Assert.Throws<InvalidDataException>(() => ByteRle.Decode(ByteRle.Encode(new byte[10]), 11));
        }

        [Test]
        public void PitchGrid_RoundTrip_IsByteExact_ForRandomCells()
        {
            using (var grid = new PitchGrid(53, 31, 0.5f, Vector2.zero, Allocator.Persistent))
            using (var loaded = new PitchGrid(53, 31, 0.5f, Vector2.zero, Allocator.Persistent))
            {
                FillRandom(grid, 9);
                byte[] blob = PitchGridSerializer.Serialize(grid);
                Assert.AreEqual(SaveLoadError.None, PitchGridSerializer.TryDeserialize(blob, loaded));
                CollectionAssert.AreEqual(
                    PitchGridSerializer.FieldBytes(grid.Cells.ToArray()),
                    PitchGridSerializer.FieldBytes(loaded.Cells.ToArray()));
                Assert.IsTrue(loaded.MoistureDirty && loaded.DamageDirty, "load must flag the visual sync");
            }
        }

        [Test]
        public void PitchGrid_SizeMismatch_IsReported_AndGridUntouched()
        {
            using (var grid = new PitchGrid(10, 10, 0.5f, Vector2.zero, Allocator.Persistent))
            using (var other = new PitchGrid(12, 10, 0.5f, Vector2.zero, Allocator.Persistent))
            {
                FillRandom(grid, 4);
                byte[] before = PitchGridSerializer.FieldBytes(other.Cells.ToArray());
                Assert.AreEqual(SaveLoadError.StadiumMismatch, PitchGridSerializer.TryDeserialize(PitchGridSerializer.Serialize(grid), other));
                CollectionAssert.AreEqual(before, PitchGridSerializer.FieldBytes(other.Cells.ToArray()));
            }
        }

        [Test]
        public void PitchGrid_DamagedBlob_IsInvalidData_NoThrow()
        {
            using (var grid = new PitchGrid(20, 12, 0.5f, Vector2.zero, Allocator.Persistent))
            {
                FillRandom(grid, 5);
                byte[] blob = PitchGridSerializer.Serialize(grid);
                var random = new System.Random(8);
                for (int k = 0; k < 200; k++)
                {
                    var damaged = (byte[])blob.Clone();
                    damaged[random.Next(damaged.Length)] ^= (byte)(1 + random.Next(255));
                    SaveLoadError error = SaveLoadError.None;
                    Assert.DoesNotThrow(() => error = PitchGridSerializer.TryDeserialize(damaged, grid));
                }
                var cut = new byte[blob.Length / 2];
                Array.Copy(blob, cut, cut.Length);
                Assert.AreEqual(SaveLoadError.InvalidData, PitchGridSerializer.TryDeserialize(cut, grid));
            }
        }

        [Test]
        public void Strokes_RoundTrip_FloatBitsExact()
        {
            var strokes = new List<LineStroke>();
            var random = new System.Random(2);
            for (int s = 0; s < 5; s++)
            {
                var stroke = new LineStroke();
                for (int i = 0; i < 50 * s; i++)
                {
                    stroke.Points.Add(new Vector2((float)(random.NextDouble() * 100 - 50), (float)(random.NextDouble() * 1e-7)));
                }
                strokes.Add(stroke);
            }
            Assert.IsTrue(LineStrokeCodec.TryDecode(LineStrokeCodec.Encode(strokes), out List<LineStroke> loaded));
            Assert.AreEqual(strokes.Count, loaded.Count);
            for (int s = 0; s < strokes.Count; s++)
            {
                Assert.AreEqual(strokes[s].Points.Count, loaded[s].Points.Count);
                for (int i = 0; i < strokes[s].Points.Count; i++)
                {
                    Assert.AreEqual(BitConverter.SingleToInt32Bits(strokes[s].Points[i].x), BitConverter.SingleToInt32Bits(loaded[s].Points[i].x));
                    Assert.AreEqual(BitConverter.SingleToInt32Bits(strokes[s].Points[i].y), BitConverter.SingleToInt32Bits(loaded[s].Points[i].y));
                }
            }
            Assert.IsFalse(LineStrokeCodec.TryDecode(new byte[] { 1, 2, 3 }, out _));
        }

        // ---------- atomic write ----------

        [Test]
        public void AtomicWrite_FailureMidway_KeepsOldFile_AndLeavesNoTemp()
        {
            string path = Path.Combine(_dir, "slot1.gksave");
            AtomicFileWriter.Write(path, new byte[] { 1, 2, 3 });
            Assert.Throws<IOException>(() => AtomicFileWriter.Write(path, stream =>
            {
                stream.Write(new byte[] { 9, 9, 9, 9 }, 0, 4);
                throw new IOException("disk yanked");
            }));
            CollectionAssert.AreEqual(new byte[] { 1, 2, 3 }, File.ReadAllBytes(path));
            Assert.IsFalse(File.Exists(path + AtomicFileWriter.TempSuffix));
        }

        [Test]
        public void AtomicWrite_Success_ReplacesAndKeepsBackup()
        {
            string path = Path.Combine(_dir, "sub", "slot1.gksave");
            AtomicFileWriter.Write(path, new byte[] { 1 });
            Assert.IsFalse(File.Exists(path + AtomicFileWriter.BackupSuffix), "first save has nothing to back up");
            AtomicFileWriter.Write(path, new byte[] { 2 });
            CollectionAssert.AreEqual(new byte[] { 2 }, File.ReadAllBytes(path));
            CollectionAssert.AreEqual(new byte[] { 1 }, File.ReadAllBytes(path + AtomicFileWriter.BackupSuffix));
        }

        [Test]
        public void AtomicWrite_StaleTempFromCrash_IsIgnored_AndOverwritten()
        {
            string path = Path.Combine(_dir, "slot1.gksave");
            File.WriteAllBytes(path, SampleContainer().ToBytes());
            File.WriteAllBytes(path + AtomicFileWriter.TempSuffix, new byte[] { 0xDE, 0xAD });
            SaveReadResult read = SaveSlotStore.Read(path, 1, null);
            Assert.IsTrue(read.Ok);
            Assert.IsFalse(read.FromBackup);
            AtomicFileWriter.Write(path, SampleContainer().ToBytes());
            Assert.IsFalse(File.Exists(path + AtomicFileWriter.TempSuffix));
        }

        // ---------- slot policy ----------

        private sealed class AddSectionMigration : ISaveMigration
        {
            public int FromVersion { get; }
            public AddSectionMigration(int from) { FromVersion = from; }
            public void Apply(SaveContainer container) => container.Set("MIG" + FromVersion, new byte[] { (byte)FromVersion });
        }

        [Test]
        public void Slot_Missing_IsNotFound()
        {
            Assert.AreEqual(SaveLoadError.NotFound, SaveSlotStore.Read(Path.Combine(_dir, "none.gksave"), 1, null).Error);
        }

        [Test]
        public void Slot_NewerVersion_IsTooNew_NoBackupFallback()
        {
            string path = Path.Combine(_dir, "slot1.gksave");
            File.WriteAllBytes(path + AtomicFileWriter.BackupSuffix, SampleContainer(1).ToBytes());
            File.WriteAllBytes(path, SampleContainer(2).ToBytes());
            SaveReadResult read = SaveSlotStore.Read(path, 1, null);
            Assert.AreEqual(SaveLoadError.TooNew, read.Error);
        }

        [Test]
        public void Slot_OlderVersion_RunsMigrationChain()
        {
            string path = Path.Combine(_dir, "slot1.gksave");
            File.WriteAllBytes(path, SampleContainer(1).ToBytes());
            var chain = new ISaveMigration[] { new AddSectionMigration(2), new AddSectionMigration(1) };
            SaveReadResult read = SaveSlotStore.Read(path, 3, chain);
            Assert.IsTrue(read.Ok, read.Error.ToString());
            Assert.AreEqual(1, read.SourceVersion);
            Assert.AreEqual(3, read.Container.FormatVersion);
            Assert.IsTrue(read.Container.TryGet("MIG1", out _));
            Assert.IsTrue(read.Container.TryGet("MIG2", out _));
        }

        [Test]
        public void Slot_OlderVersion_WithGapInChain_IsNoMigration()
        {
            string path = Path.Combine(_dir, "slot1.gksave");
            File.WriteAllBytes(path, SampleContainer(1).ToBytes());
            SaveReadResult read = SaveSlotStore.Read(path, 3, new ISaveMigration[] { new AddSectionMigration(2) });
            Assert.AreEqual(SaveLoadError.NoMigration, read.Error);
        }

        [Test]
        public void Slot_CorruptMain_FallsBackToBackup()
        {
            string path = Path.Combine(_dir, "slot1.gksave");
            AtomicFileWriter.Write(path, SampleContainer().ToBytes());
            AtomicFileWriter.Write(path, SampleContainer().ToBytes()); // now .bak exists
            byte[] main = File.ReadAllBytes(path);
            main[main.Length - 5] ^= 0xFF;
            File.WriteAllBytes(path, main);

            SaveReadResult read = SaveSlotStore.Read(path, 1, null);
            Assert.IsTrue(read.Ok);
            Assert.IsTrue(read.FromBackup);
            Assert.AreEqual(SaveLoadError.Corrupt, read.MainError);
        }

        [Test]
        public void Slot_ValidatorFailure_AlsoFallsBack_AndExceptionsAreContained()
        {
            string path = Path.Combine(_dir, "slot1.gksave");
            AtomicFileWriter.Write(path, SampleContainer().ToBytes());
            var marked = SampleContainer();
            marked.Set("BAD!", new byte[] { 1 });
            AtomicFileWriter.Write(path, marked.ToBytes());

            SaveReadResult read = SaveSlotStore.Read(path, 1, null,
                c => c.TryGet("BAD!", out _) ? throw new InvalidOperationException("decoder bug") : SaveLoadError.None);
            Assert.IsTrue(read.Ok);
            Assert.IsTrue(read.FromBackup);
            Assert.AreEqual(SaveLoadError.InvalidData, read.MainError);
        }

        [Test]
        public void Slot_BothCorrupt_ReportsMainError()
        {
            string path = Path.Combine(_dir, "slot1.gksave");
            File.WriteAllBytes(path, new byte[] { 1, 2, 3 });
            File.WriteAllBytes(path + AtomicFileWriter.BackupSuffix, new byte[] { 4, 5, 6 });
            SaveReadResult read = SaveSlotStore.Read(path, 1, null);
            Assert.AreEqual(SaveLoadError.Corrupt, read.Error);
            Assert.IsFalse(string.IsNullOrEmpty(SaveSlotStore.Describe(read.Error)));
        }

        private static void FillRandom(PitchGrid grid, int seed)
        {
            var random = new System.Random(seed);
            var cells = grid.Cells;
            for (int i = 0; i < cells.Length; i++)
            {
                cells[i] = new CellState
                {
                    GrassHeightMm = (half)(float)(random.NextDouble() * 60.0),
                    Health = (byte)random.Next(101),
                    Moisture = (byte)random.Next(101),
                    Compaction = (byte)random.Next(256),
                    Damage = (byte)random.Next(101),
                    PaintCoverage = (byte)(i % 11 == 0 ? random.Next(101) : 0),
                    ZoneId = (byte)random.Next(256),
                    PatternDirX = (half)(float)(random.NextDouble() * 2 - 1),
                    PatternDirY = new half { value = (ushort)random.Next(65536) }, // any bit pattern, NaNs included
                    RegrowthNights = (byte)random.Next(5)
                };
            }
        }
    }
}
