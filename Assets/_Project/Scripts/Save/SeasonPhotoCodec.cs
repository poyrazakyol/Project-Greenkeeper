using System.Collections.Generic;
using System.IO;
using Greenkeeper.Core;

namespace Greenkeeper.Gameplay
{
    /// <summary>
    /// PHOT section (M.10d): the season card's pictures. Optional both ways:
    /// older saves have none, and pictures that cannot be read are dropped
    /// instead of refusing the save.
    /// </summary>
    public static class SeasonPhotoCodec
    {
        private const byte Version = 1;
        private const int MaxPhotos = 2;
        private const int MaxBytes = 1 << 20;

        public static byte[] Encode(IReadOnlyList<SeasonPhoto> photos)
        {
            using (var stream = new MemoryStream())
            using (var writer = new BinaryWriter(stream))
            {
                writer.Write(Version);
                writer.Write((byte)photos.Count);
                foreach (SeasonPhoto photo in photos)
                {
                    writer.Write(photo.Day);
                    writer.Write(photo.Tier);
                    writer.Write(photo.Jpg.Length);
                    writer.Write(photo.Jpg);
                }
                writer.Flush();
                return stream.ToArray();
            }
        }

        /// <summary>The stored pictures, first match first; empty when the section is not usable.</summary>
        public static List<SeasonPhoto> Decode(byte[] bytes)
        {
            var photos = new List<SeasonPhoto>();
            try
            {
                using (var reader = new BinaryReader(new MemoryStream(bytes)))
                {
                    if (reader.ReadByte() != Version)
                    {
                        return photos;
                    }
                    int count = reader.ReadByte();
                    for (int i = 0; i < count && i < MaxPhotos; i++)
                    {
                        var photo = new SeasonPhoto { Day = reader.ReadInt32(), Tier = reader.ReadInt32() };
                        int length = reader.ReadInt32();
                        if (length < 4 || length > MaxBytes)
                        {
                            return new List<SeasonPhoto>();
                        }
                        photo.Jpg = reader.ReadBytes(length);
                        if (photo.Jpg.Length != length || photo.Jpg[0] != 0xFF || photo.Jpg[1] != 0xD8)
                        {
                            return new List<SeasonPhoto>(); // cut off or not a JPG
                        }
                        photos.Add(photo);
                    }
                }
            }
            catch (EndOfStreamException)
            {
                photos.Clear();
            }
            return photos;
        }
    }
}
