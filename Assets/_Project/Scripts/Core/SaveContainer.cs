using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace Greenkeeper.Core
{
    /// <summary>Why a save could not be read (M.8). Never surfaced as an exception.</summary>
    public enum SaveLoadError
    {
        None,
        NotFound,
        IoError,
        /// <summary>Bad magic, truncated data, header or section checksum mismatch.</summary>
        Corrupt,
        /// <summary>Written by a newer build (format version above ours).</summary>
        TooNew,
        /// <summary>Older format with no migration path to the current version.</summary>
        NoMigration,
        MissingSection,
        /// <summary>Checksums pass but a section does not decode (JSON / binary layout).</summary>
        InvalidData,
        /// <summary>The pitch grid does not match this stadium's size.</summary>
        StadiumMismatch
    }

    /// <summary>
    /// Single-file save container (M.8; 📌 TDD §9 describes a folder of
    /// meta.json + state.json + pitch.bin — one file is replaced atomically,
    /// three are not). Layout, little-endian:
    /// <code>
    /// "GKSV" | int32 formatVersion | int32 sectionCount
    /// sectionCount × { 4-char id | int32 length | uint32 crc32 }
    /// uint32 headerCrc (over everything above) | payloads in table order
    /// </code>
    /// Pure C#. Parsing never throws: corrupt input becomes an error code.
    /// </summary>
    public sealed class SaveContainer
    {
        public const string Magic = "GKSV";
        private const int MaxSections = 64;

        private readonly List<KeyValuePair<string, byte[]>> _sections = new List<KeyValuePair<string, byte[]>>();

        public int FormatVersion { get; set; }

        public IReadOnlyList<KeyValuePair<string, byte[]>> Sections => _sections;

        public SaveContainer(int formatVersion)
        {
            FormatVersion = formatVersion;
        }

        /// <summary>Adds or replaces a section. Ids are exactly four ASCII characters.</summary>
        public void Set(string id, byte[] data)
        {
            ValidateId(id);
            if (data == null)
            {
                throw new ArgumentNullException(nameof(data));
            }
            for (int i = 0; i < _sections.Count; i++)
            {
                if (_sections[i].Key == id)
                {
                    _sections[i] = new KeyValuePair<string, byte[]>(id, data);
                    return;
                }
            }
            _sections.Add(new KeyValuePair<string, byte[]>(id, data));
        }

        public bool Remove(string id)
        {
            for (int i = 0; i < _sections.Count; i++)
            {
                if (_sections[i].Key == id)
                {
                    _sections.RemoveAt(i);
                    return true;
                }
            }
            return false;
        }

        public bool TryGet(string id, out byte[] data)
        {
            for (int i = 0; i < _sections.Count; i++)
            {
                if (_sections[i].Key == id)
                {
                    data = _sections[i].Value;
                    return true;
                }
            }
            data = null;
            return false;
        }

        public byte[] ToBytes()
        {
            using (var stream = new MemoryStream())
            {
                WriteTo(stream);
                return stream.ToArray();
            }
        }

        public void WriteTo(Stream stream)
        {
            var header = new MemoryStream();
            using (var writer = new BinaryWriter(header, Encoding.ASCII, leaveOpen: true))
            {
                writer.Write(Encoding.ASCII.GetBytes(Magic));
                writer.Write(FormatVersion);
                writer.Write(_sections.Count);
                foreach (KeyValuePair<string, byte[]> section in _sections)
                {
                    writer.Write(Encoding.ASCII.GetBytes(section.Key));
                    writer.Write(section.Value.Length);
                    writer.Write(Crc32.Compute(section.Value));
                }
            }
            byte[] headerBytes = header.ToArray();
            stream.Write(headerBytes, 0, headerBytes.Length);
            byte[] headerCrc = BitConverter.GetBytes(Crc32.Compute(headerBytes));
            if (!BitConverter.IsLittleEndian)
            {
                Array.Reverse(headerCrc);
            }
            stream.Write(headerCrc, 0, 4);
            foreach (KeyValuePair<string, byte[]> section in _sections)
            {
                stream.Write(section.Value, 0, section.Value.Length);
            }
        }

        /// <summary>
        /// Parses and verifies a container. Only structural checks happen
        /// here (magic, sizes, checksums); version policy is the caller's.
        /// </summary>
        public static SaveLoadError TryParse(byte[] bytes, out SaveContainer container)
        {
            container = null;
            if (bytes == null || bytes.Length < 16)
            {
                return SaveLoadError.Corrupt;
            }
            try
            {
                using (var reader = new BinaryReader(new MemoryStream(bytes, false), Encoding.ASCII))
                {
                    string magic = Encoding.ASCII.GetString(reader.ReadBytes(4));
                    if (magic != Magic)
                    {
                        return SaveLoadError.Corrupt;
                    }
                    int version = reader.ReadInt32();
                    int count = reader.ReadInt32();
                    if (count < 0 || count > MaxSections)
                    {
                        return SaveLoadError.Corrupt;
                    }
                    int headerLength = 12 + count * 12;
                    if (bytes.Length < headerLength + 4)
                    {
                        return SaveLoadError.Corrupt;
                    }
                    var ids = new string[count];
                    var lengths = new int[count];
                    var crcs = new uint[count];
                    for (int i = 0; i < count; i++)
                    {
                        ids[i] = Encoding.ASCII.GetString(reader.ReadBytes(4));
                        lengths[i] = reader.ReadInt32();
                        crcs[i] = reader.ReadUInt32();
                    }
                    uint headerCrc = reader.ReadUInt32();
                    if (headerCrc != Crc32.Compute(bytes, 0, headerLength))
                    {
                        return SaveLoadError.Corrupt;
                    }

                    var result = new SaveContainer(version);
                    long offset = headerLength + 4;
                    for (int i = 0; i < count; i++)
                    {
                        if (lengths[i] < 0 || offset + lengths[i] > bytes.Length)
                        {
                            return SaveLoadError.Corrupt;
                        }
                        var data = new byte[lengths[i]];
                        Buffer.BlockCopy(bytes, (int)offset, data, 0, lengths[i]);
                        if (Crc32.Compute(data) != crcs[i])
                        {
                            return SaveLoadError.Corrupt;
                        }
                        result._sections.Add(new KeyValuePair<string, byte[]>(ids[i], data));
                        offset += lengths[i];
                    }
                    if (offset != bytes.Length)
                    {
                        return SaveLoadError.Corrupt; // trailing garbage = not what we wrote
                    }
                    container = result;
                    return SaveLoadError.None;
                }
            }
            catch (Exception)
            {
                return SaveLoadError.Corrupt;
            }
        }

        private static void ValidateId(string id)
        {
            if (id == null || id.Length != 4)
            {
                throw new ArgumentException("Section id must be exactly 4 characters.", nameof(id));
            }
            foreach (char c in id)
            {
                if (c > 127)
                {
                    throw new ArgumentException("Section id must be ASCII.", nameof(id));
                }
            }
        }
    }
}
