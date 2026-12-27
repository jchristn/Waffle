namespace Waffle.Benchmarks.Data
{
    using System;
    using System.IO;

    /// <summary>
    /// Decompresses a Snappy block. Thread safe (stateless).
    /// </summary>
    internal static class SnappyDecoder
    {
        private const int _MaxLength = 256 * 1024 * 1024;

        internal static byte[] Decode(ReadOnlySpan<byte> source)
        {
            int at = 0;
            int length = 0;
            for (int shift = 0; ; shift += 7)
            {
                if (shift > 28) throw Damaged();
                byte b = source[at++];
                length |= (b & 0x7F) << shift;
                if (b < 0x80) break;
            }
            if (length < 0 || length > _MaxLength) throw Damaged();
            byte[] ret = new byte[length];
            int done = 0;
            while (at < source.Length)
            {
                int tag = source[at++];
                int size = tag >> 2;
                int offset;
                switch (tag & 3)
                {
                    case 0:
                        if (size >= 60)
                        {
                            int bytes = size - 59;
                            size = 0;
                            for (int i = 0; i < bytes; i++) size |= source[at++] << (8 * i);
                        }
                        size++;
                        if (size < 1 || size > length - done || size > source.Length - at) throw Damaged();
                        source.Slice(at, size).CopyTo(ret.AsSpan(done));
                        at += size;
                        done += size;
                        continue;
                    case 1:
                        size = (size & 7) + 4;
                        offset = ((tag >> 5) << 8) | source[at++];
                        break;
                    case 2:
                        size++;
                        offset = source[at] | (source[at + 1] << 8);
                        at += 2;
                        break;
                    default:
                        size++;
                        offset = source[at] | (source[at + 1] << 8) | (source[at + 2] << 16) | (source[at + 3] << 24);
                        at += 4;
                        break;
                }
                if (offset < 1 || offset > done || size > length - done) throw Damaged();
                // The copy may overlap what it writes, so it goes byte by byte.
                for (int i = 0; i < size; i++, done++) ret[done] = ret[done - offset];
            }
            if (done != length) throw Damaged();
            return ret;
        }

        private static InvalidDataException Damaged()
        {
            return new InvalidDataException("The compressed data is damaged.");
        }
    }
}
