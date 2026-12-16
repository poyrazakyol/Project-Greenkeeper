using System;
using System.IO;

namespace Greenkeeper.Core
{
    /// <summary>
    /// PackBits-style byte run-length coding for the pitch grid planes (TDD
    /// §9 "kanal-bazlı RLE"). Control byte c: c &lt; 128 → c+1 literal bytes
    /// follow; c ≥ 128 → the next byte repeats (c − 125) times (3–130).
    /// Pure C#; Decode throws InvalidDataException on malformed input.
    /// </summary>
    public static class ByteRle
    {
        private const int MaxLiteral = 128;
        private const int MinRun = 3;
        private const int MaxRun = 130;

        public static byte[] Encode(byte[] source)
        {
            if (source == null)
            {
                throw new ArgumentNullException(nameof(source));
            }
            var output = new MemoryStream(source.Length / 4 + 16);
            int i = 0;
            int literalStart = 0;
            while (i < source.Length)
            {
                int run = 1;
                while (i + run < source.Length && run < MaxRun && source[i + run] == source[i])
                {
                    run++;
                }
                if (run >= MinRun)
                {
                    FlushLiterals(output, source, literalStart, i);
                    output.WriteByte((byte)(run + 125));
                    output.WriteByte(source[i]);
                    i += run;
                    literalStart = i;
                }
                else
                {
                    i++;
                    if (i - literalStart == MaxLiteral)
                    {
                        FlushLiterals(output, source, literalStart, i);
                        literalStart = i;
                    }
                }
            }
            FlushLiterals(output, source, literalStart, source.Length);
            return output.ToArray();
        }

        public static byte[] Decode(byte[] encoded, int expectedLength)
        {
            if (encoded == null || expectedLength < 0)
            {
                throw new InvalidDataException("RLE: no data.");
            }
            var result = new byte[expectedLength];
            int read = 0;
            int written = 0;
            while (read < encoded.Length)
            {
                int control = encoded[read++];
                if (control < MaxLiteral)
                {
                    int count = control + 1;
                    if (read + count > encoded.Length || written + count > expectedLength)
                    {
                        throw new InvalidDataException("RLE: literal overruns.");
                    }
                    Buffer.BlockCopy(encoded, read, result, written, count);
                    read += count;
                    written += count;
                }
                else
                {
                    int count = control - 125;
                    if (read >= encoded.Length || written + count > expectedLength)
                    {
                        throw new InvalidDataException("RLE: run overruns.");
                    }
                    byte value = encoded[read++];
                    for (int k = 0; k < count; k++)
                    {
                        result[written++] = value;
                    }
                }
            }
            if (written != expectedLength)
            {
                throw new InvalidDataException("RLE: length mismatch.");
            }
            return result;
        }

        private static void FlushLiterals(Stream output, byte[] source, int start, int end)
        {
            int count = end - start;
            if (count <= 0)
            {
                return;
            }
            output.WriteByte((byte)(count - 1));
            output.Write(source, start, count);
        }
    }
}
