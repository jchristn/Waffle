namespace Waffle.Benchmarks.Data
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Text;

    /// <summary>
    /// Reads structures in the compact protocol of Thrift, in which Parquet keeps its metadata, as fields by number. Not thread safe.
    /// </summary>
    internal sealed class ThriftReader
    {
        private const int _MaxDepth = 32;
        private readonly byte[] _Data;

        internal int Position { get; private set; }

        internal ThriftReader(byte[] data, int position)
        {
            ArgumentNullException.ThrowIfNull(data);
            ArgumentOutOfRangeException.ThrowIfNegative(position);
            _Data = data;
            Position = position;
        }

        internal Dictionary<int, object> Structure(int depth = 0)
        {
            if (depth > _MaxDepth) throw new InvalidDataException("The metadata is nested too deeply.");
            Dictionary<int, object> ret = new Dictionary<int, object>();
            int id = 0;
            while (true)
            {
                int head = _Data[Position++];
                if (head == 0) return ret;
                id = head >> 4 == 0 ? (int)Signed() : id + (head >> 4);
                int type = head & 15;
                ret[id] = type == 1 ? true : type == 2 ? false : Value(type, depth);
            }
        }

        private object Value(int type, int depth)
        {
            switch (type)
            {
                case 1:
                case 2:
                    return _Data[Position++] == 1;
                case 3:
                    return (long)(sbyte)_Data[Position++];
                case 4:
                case 5:
                case 6:
                    return Signed();
                case 7:
                    Position += 8;
                    return BitConverter.ToDouble(_Data, Position - 8);
                case 8:
                    int length = checked((int)Unsigned());
                    Position += length;
                    return Encoding.UTF8.GetString(_Data, Position - length, length);
                case 9:
                case 10:
                    int head = _Data[Position++];
                    int count = head >> 4 == 15 ? checked((int)Unsigned()) : head >> 4;
                    List<object> items = new List<object>();
                    for (int i = 0; i < count; i++) items.Add(Value(head & 15, depth + 1));
                    return items;
                case 12:
                    return Structure(depth + 1);
                default:
                    throw new InvalidDataException("The metadata has a field of the unknown type " + type + ".");
            }
        }

        private long Signed()
        {
            ulong v = Unsigned();
            return (long)(v >> 1) ^ -(long)(v & 1);
        }

        private ulong Unsigned()
        {
            ulong ret = 0;
            for (int shift = 0; shift < 64; shift += 7)
            {
                byte b = _Data[Position++];
                ret |= (ulong)(b & 0x7F) << shift;
                if (b < 0x80) return ret;
            }
            throw new InvalidDataException("The metadata has a number that is too long.");
        }
    }
}
