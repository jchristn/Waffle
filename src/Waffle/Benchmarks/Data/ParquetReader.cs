namespace Waffle.Benchmarks.Data
{
    using System;
    using System.Buffers.Binary;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Text;

    /// <summary>
    /// Reads the columns of a Parquet file. It knows what the pinned files of the benchmarks use, and refuses anything else: whole numbers, texts and
    /// lists of texts, plain or with a dictionary, in Snappy or not compressed. Thread safe (stateless).
    /// </summary>
    internal static class ParquetReader
    {
        /// <summary>
        /// Read every column.
        /// </summary>
        /// <param name="file">Content of the file.</param>
        /// <returns>Values by column name: long, string, a list of strings, or null.</returns>
        /// <exception cref="InvalidDataException">The file is damaged or uses something that is not supported.</exception>
        internal static Dictionary<string, List<object?>> Read(byte[] file)
        {
            ArgumentNullException.ThrowIfNull(file);
            if (file.Length < 12 || !file.AsSpan(file.Length - 4).SequenceEqual("PAR1"u8)) throw new InvalidDataException("This is not a Parquet file.");
            try
            {
                int length = BinaryPrimitives.ReadInt32LittleEndian(file.AsSpan(file.Length - 8));
                Dictionary<int, object> footer = new ThriftReader(file, file.Length - 8 - length).Structure();
                Dictionary<string, List<object?>> ret = new Dictionary<string, List<object?>>(StringComparer.Ordinal);
                foreach (Dictionary<int, object> group in Items(footer, 4))
                    foreach (Dictionary<int, object> chunk in Items(group, 1))
                    {
                        Dictionary<int, object> column = (Dictionary<int, object>)chunk[3];
                        List<object> path = (List<object>)column[3];
                        if (path.Count != 1 && path.Count != 3) throw new InvalidDataException("The column " + String.Join('.', path) + " has an unknown shape.");
                        List<object?>? values;
                        if (!ret.TryGetValue((string)path[0], out values)) ret[(string)path[0]] = values = new List<object?>();
                        Column(file, column, path.Count == 3, values);
                    }
                long rows = (long)footer[3];
                if (ret.Values.Any(v => v.Count != rows)) throw new InvalidDataException("A column does not have " + rows + " rows.");
                return ret;
            }
            catch (Exception ex) when (ex is IndexOutOfRangeException || ex is ArgumentException || ex is InvalidCastException || ex is KeyNotFoundException || ex is OverflowException)
            {
                throw new InvalidDataException("The Parquet file is damaged: " + ex.Message, ex);
            }
        }

        private static IEnumerable<Dictionary<int, object>> Items(Dictionary<int, object> from, int field)
        {
            return ((List<object>)from[field]).Cast<Dictionary<int, object>>();
        }

        private static void Column(byte[] file, Dictionary<int, object> column, bool list, List<object?> into)
        {
            long type = (long)column[1];
            long codec = (long)column[4];
            long left = (long)column[5];
            if ((type != 2 && type != 6) || (codec != 0 && codec != 1)) throw new InvalidDataException("The file has a column type or a compression that is not supported.");
            object? dictionaryAt;
            int at = (int)(column.TryGetValue(11, out dictionaryAt) ? (long)dictionaryAt : (long)column[9]);
            List<object> dictionary = new List<object>();
            while (left > 0)
            {
                ThriftReader reader = new ThriftReader(file, at);
                Dictionary<int, object> header = reader.Structure();
                int size = (int)(long)header[3];
                ReadOnlySpan<byte> body = file.AsSpan(reader.Position, size);
                long kind = (long)header[1];
                if (kind != 0 && kind != 2) throw new InvalidDataException("The file has a page type that is not supported.");
                byte[] page = codec == 1 ? SnappyDecoder.Decode(body) : body.ToArray();
                at = reader.Position + size;
                if (kind == 2)
                {
                    dictionary = Plain(page, 0, (int)(long)((Dictionary<int, object>)header[7])[1], type);
                    continue;
                }
                Dictionary<int, object> data = (Dictionary<int, object>)header[5];
                int count = (int)(long)data[1];
                int position = 0;
                int[] repetition = list ? Levels(page, ref position, count, 1) : new int[count];
                int[] definition = Levels(page, ref position, count, list ? 2 : 1);
                int present = list ? 3 : 1;
                int filled = definition.Count(d => d == present);
                long encoding = (long)data[2];
                List<object> values;
                if (encoding == 0) values = Plain(page, position, filled, type);
                else if (encoding == 2 || encoding == 8) values = Packed(page, position + 1, page.Length, filled, page[position]).Select(i => dictionary[i]).ToList();
                else throw new InvalidDataException("The file has an encoding that is not supported.");
                int next = 0;
                for (int i = 0; i < count; i++)
                {
                    object? value = definition[i] == present ? values[next++] : null;
                    if (!list) into.Add(value);
                    else
                    {
                        if (repetition[i] == 0) into.Add(definition[i] == 0 ? null : new List<string>());
                        if (value != null) ((List<string>)into[into.Count - 1]!).Add((string)value);
                    }
                }
                left -= count;
            }
        }

        private static List<object> Plain(byte[] page, int at, int count, long type)
        {
            List<object> ret = new List<object>(count);
            for (int i = 0; i < count; i++)
            {
                if (type == 2)
                {
                    ret.Add(BinaryPrimitives.ReadInt64LittleEndian(page.AsSpan(at)));
                    at += 8;
                    continue;
                }
                int length = BinaryPrimitives.ReadInt32LittleEndian(page.AsSpan(at));
                ret.Add(Encoding.UTF8.GetString(page, at + 4, length));
                at += 4 + length;
            }
            return ret;
        }

        private static int[] Levels(byte[] page, ref int at, int count, int width)
        {
            int length = BinaryPrimitives.ReadInt32LittleEndian(page.AsSpan(at));
            int start = at + 4;
            at = start + length;
            return Packed(page, start, at, count, width);
        }

        // Runs of one value, and groups of eight values in few bits.
        private static int[] Packed(byte[] page, int at, int end, int count, int width)
        {
            int[] ret = new int[count];
            int done = 0;
            while (done < count)
            {
                if (at >= end && width > 0) throw new InvalidDataException("A page of the file ends too early.");
                int head = 0;
                for (int shift = 0; ; shift += 7)
                {
                    byte b = page[at++];
                    head |= (b & 0x7F) << shift;
                    if (b < 0x80) break;
                }
                if (head == 0) throw new InvalidDataException("A page of the file has an empty run.");
                if ((head & 1) == 0)
                {
                    int value = 0;
                    for (int i = 0; i < (width + 7) / 8; i++) value |= page[at++] << (8 * i);
                    for (int i = 0; i < head >> 1 && done < count; i++) ret[done++] = value;
                    continue;
                }
                int bytes = (head >> 1) * width;
                for (int i = 0; i < (head >> 1) * 8 && done < count; i++)
                {
                    int value = 0;
                    for (int b = 0; b < width; b++)
                    {
                        int bit = i * width + b;
                        value |= ((page[at + (bit >> 3)] >> (bit & 7)) & 1) << b;
                    }
                    ret[done++] = value;
                }
                at += bytes;
            }
            return ret;
        }
    }
}
