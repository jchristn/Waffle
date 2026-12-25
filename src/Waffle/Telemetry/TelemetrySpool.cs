namespace Waffle.Telemetry
{
    using System;
    using System.Collections.Generic;
    using System.IO;

    /// <summary>
    /// Holds serialized records on disk, first in first out, in files that are deleted once read. Not thread safe.
    /// </summary>
    internal sealed class TelemetrySpool : IDisposable
    {
        private const long _MaxSegmentBytes = 4194304;
        private readonly string _Prefix;
        private readonly long _MaxBytes;
        private readonly long _SegmentBytes;
        private readonly Queue<string> _Segments = new Queue<string>();
        private readonly Dictionary<string, long> _Sizes = new Dictionary<string, long>(StringComparer.Ordinal);
        private FileStream? _Tail = null;
        private int _Counter = 0;

        internal long Bytes { get; private set; } = 0;

        internal long PeakBytes { get; private set; } = 0;

        internal long MaxBytes
        {
            get { return _MaxBytes; }
        }

        internal bool Empty
        {
            get { return _Segments.Count == 0; }
        }

        internal TelemetrySpool(string? directory, long maxBytes)
        {
            _MaxBytes = Guard.AtLeastZero(maxBytes);
            _SegmentBytes = Math.Clamp(_MaxBytes / 8, 1, _MaxSegmentBytes);
            _Prefix = Path.Combine(Path.GetFullPath(String.IsNullOrEmpty(directory) ? Path.GetTempPath() : directory), "waffle-spool-" + Guid.NewGuid().ToString("N") + "-");
        }

        /// <summary>
        /// Append a record.
        /// </summary>
        /// <returns>False when there is no room.</returns>
        /// <exception cref="IOException">The file could not be written.</exception>
        /// <exception cref="UnauthorizedAccessException">The folder may not be written.</exception>
        internal bool TryAppend(byte[] line, long limit)
        {
            ArgumentNullException.ThrowIfNull(line);
            if (Bytes + line.Length + 1 > Math.Min(limit, _MaxBytes)) return false;
            if (_Tail == null)
            {
                string path = _Prefix + (_Counter++) + ".jsonl";
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                FileStreamOptions o = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write, Share = FileShare.Read, BufferSize = 65536 };
                if (!OperatingSystem.IsWindows()) o.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
                _Tail = new FileStream(path, o);
                _Segments.Enqueue(path);
                _Sizes[path] = 0;
            }
            _Tail.Write(line, 0, line.Length);
            _Tail.WriteByte((byte)'\n');
            _Sizes[_Tail.Name] = _Sizes[_Tail.Name] + line.Length + 1;
            Bytes += line.Length + 1;
            PeakBytes = Math.Max(PeakBytes, Bytes);
            if (_Sizes[_Tail.Name] >= _SegmentBytes) CloseTail();
            return true;
        }

        /// <summary>
        /// Take the oldest file: its lines, or an empty list when there is none.
        /// </summary>
        /// <exception cref="IOException">The file could not be read.</exception>
        internal List<byte[]> Take()
        {
            List<byte[]> ret = new List<byte[]>();
            if (_Segments.Count == 0) return ret;
            if (_Segments.Count == 1) CloseTail();
            string path = _Segments.Dequeue();
            Bytes -= _Sizes[path];
            _Sizes.Remove(path);
            byte[] all = File.ReadAllBytes(path);
            File.Delete(path);
            int start = 0;
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] != (byte)'\n') continue;
                ret.Add(all.AsSpan(start, i - start).ToArray());
                start = i + 1;
            }
            return ret;
        }

        public void Dispose()
        {
            CloseTail();
            foreach (string path in _Segments)
            {
                try { File.Delete(path); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
            _Segments.Clear();
            _Sizes.Clear();
            Bytes = 0;
        }

        private void CloseTail()
        {
            _Tail?.Dispose();
            _Tail = null;
        }
    }
}
