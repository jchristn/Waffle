namespace Waffle.Runner.Spool
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.IO;
    using System.Linq;
    using System.Text;
    using Waffle.Hashing;
    using Waffle.Runner.Protocol;
    using Waffle.Runner.Security;

    /// <summary>
    /// The sequenced messages of one lease on disk. A message is on the disk before Append returns, and stays until it is
    /// acknowledged. Messages are lines of the form "sequence checksum json" in segment files named after their first
    /// sequence. Thread safe.
    /// </summary>
    public class RunnerSpool : IDisposable
    {
        private const string _Prefix = "spool-";
        private const string _Suffix = ".log";
        private readonly object _Lock = new object();
        private readonly string _Folder;
        private readonly string _RunId;
        private readonly long _LeaseEpoch;
        private readonly RunnerSpoolBudget _Budget;
        private readonly RunnerSecrets _Secrets;
        private readonly long _SegmentBytes;
        private readonly SortedDictionary<long, RunnerSpoolEntry> _Entries = new SortedDictionary<long, RunnerSpoolEntry>();
        private readonly SortedDictionary<long, long> _Segments = new SortedDictionary<long, long>();
        private FileStream? _Active = null;
        private long _ActiveFirst = 1;
        private long _Last = 0;
        private long _Acknowledged = 0;
        private long _Damaged = 0;
        private bool _Ended = false;
        private bool _Disposed = false;

        /// <summary>
        /// Highest sequence written, or 0.
        /// </summary>
        public long LastSequence
        {
            get { lock (_Lock) return _Last; }
        }

        /// <summary>
        /// Highest sequence that the server acknowledged, or 0.
        /// </summary>
        public long AcknowledgedSequence
        {
            get { lock (_Lock) return _Acknowledged; }
        }

        /// <summary>
        /// Messages that were damaged on disk and are replaced by an empty batch.
        /// </summary>
        public long DamagedMessages
        {
            get { lock (_Lock) return _Damaged; }
        }

        /// <summary>
        /// Whether the last message is the end of the run.
        /// </summary>
        public bool Ended
        {
            get { lock (_Lock) return _Ended; }
        }

        /// <summary>
        /// Open the spool of a lease, or start a new one. A line that was cut off when the process or computer stopped is
        /// removed.
        /// </summary>
        /// <param name="folder">Folder of the run. Not empty. Created when missing.</param>
        /// <param name="runId">Run id.</param>
        /// <param name="leaseEpoch">Lease epoch, at least 1.</param>
        /// <param name="budget">Shared limit. Not null.</param>
        /// <param name="secrets">Known secrets. Not null.</param>
        /// <param name="segmentBytes">Size at which a new file is started. Default 8 MiB, minimum 1.</param>
        /// <exception cref="ArgumentException">An argument is empty or out of range.</exception>
        /// <exception cref="IOException">The folder cannot be used.</exception>
        public RunnerSpool(string folder, string runId, long leaseEpoch, RunnerSpoolBudget budget, RunnerSecrets secrets, long segmentBytes = 8 * 1024 * 1024)
        {
            _Folder = RunnerGuard.Text(folder, 4096, nameof(folder));
            _RunId = RunnerGuard.Id(runId, nameof(runId));
            _LeaseEpoch = RunnerGuard.Range(leaseEpoch, 1, Int64.MaxValue, nameof(leaseEpoch));
            _Budget = RunnerGuard.NotNull(budget, nameof(budget));
            _Secrets = RunnerGuard.NotNull(secrets, nameof(secrets));
            _SegmentBytes = RunnerGuard.Range(segmentBytes, 1, Int64.MaxValue, nameof(segmentBytes));
            RunnerFiles.EnsureFolder(_Folder);
            Scan();
        }

        /// <summary>
        /// Number a message and write it. Known secrets are removed first, except from telemetry batches, whose records were
        /// cleaned when they were made.
        /// </summary>
        /// <param name="message">Message. Not null. Its run, lease and sequence are set here.</param>
        /// <returns>The sequence.</returns>
        /// <exception cref="ArgumentNullException">Message is null.</exception>
        /// <exception cref="InvalidOperationException">The run has already ended.</exception>
        /// <exception cref="IOException">The message could not be written. The spool is unchanged.</exception>
        /// <exception cref="ObjectDisposedException">The spool is closed.</exception>
        public long Append(RunnerSequencedMessage message)
        {
            ArgumentNullException.ThrowIfNull(message);
            lock (_Lock)
            {
                ObjectDisposedException.ThrowIf(_Disposed, this);
                if (_Ended) throw new InvalidOperationException("Run " + _RunId + " has already ended.");
                message.RunId = _RunId;
                message.LeaseEpoch = _LeaseEpoch;
                message.Sequence = _Last + 1;
                message.DeliveryId = DeliveryId(message.Sequence);
                string json = RunnerProtocol.Serialize(message);
                if (message is not RunnerTelemetryBatch) json = _Secrets.ScrubJson(json);

                if (_Active == null || _Segments[_ActiveFirst] >= _SegmentBytes)
                {
                    try { StartSegment(message.Sequence); }
                    catch (UnauthorizedAccessException ex) { throw new IOException("Could not write to " + _Folder + ": " + ex.Message, ex); }
                }
                byte[] line = Encoding.UTF8.GetBytes(Header(message.Sequence, json) + json + "\n");
                int header = Encoding.UTF8.GetByteCount(Header(message.Sequence, json));
                long offset = _Segments[_ActiveFirst];
                try
                {
                    _Active!.Seek(offset, SeekOrigin.Begin);
                    _Active.Write(line, 0, line.Length);
                    _Active.Flush(true);
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                    // Leave no half line behind that a later message would follow.
                    try { _Active!.SetLength(offset); }
                    catch (IOException) { }
                    throw new IOException("Could not write to " + _Folder + ": " + ex.Message, ex);
                }
                _Segments[_ActiveFirst] = offset + line.Length;
                _Budget.Add(line.Length);
                _Last = message.Sequence;
                _Entries[_Last] = new RunnerSpoolEntry(_Last, SegmentPath(_ActiveFirst), offset + header, line.Length - header - 1, null);
                _Ended = message is RunnerRunCompleted;
                return _Last;
            }
        }

        /// <summary>
        /// Read the message after a sequence.
        /// </summary>
        /// <param name="sequence">Sequence, 0 or more.</param>
        /// <returns>JSON text of message sequence + 1, or null when there is none or it was acknowledged.</returns>
        /// <exception cref="IOException">The message cannot be read.</exception>
        public string? ReadAfter(long sequence)
        {
            lock (_Lock)
            {
                RunnerSpoolEntry? entry;
                if (_Disposed || !_Entries.TryGetValue(sequence + 1, out entry)) return null;
                if (entry.Replacement != null) return entry.Replacement;
                byte[] bytes = new byte[entry.Length];
                using (FileStream stream = new FileStream(entry.Segment!, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                {
                    stream.Seek(entry.Offset, SeekOrigin.Begin);
                    stream.ReadExactly(bytes);
                }
                return Encoding.UTF8.GetString(bytes);
            }
        }

        /// <summary>
        /// Forget every message up to a sequence. A lower or unknown sequence has no effect beyond the messages that exist.
        /// </summary>
        /// <param name="sequence">Sequence that the server stored.</param>
        /// <returns>True when something new was acknowledged.</returns>
        public bool Acknowledge(long sequence)
        {
            lock (_Lock)
            {
                long upTo = Math.Min(sequence, _Last);
                if (_Disposed || upTo <= _Acknowledged) return false;
                foreach (long key in _Entries.Keys.TakeWhile(k => k <= upTo).ToList()) _Entries.Remove(key);
                _Acknowledged = upTo;
                DeleteDelivered();
                RunnerFiles.WriteAtomic(Path.Combine(_Folder, "acknowledged"), upTo.ToString(CultureInfo.InvariantCulture), false);
                return true;
            }
        }

        /// <summary>
        /// Accept what the server has after a reconnect. When it has messages that this disk lost, numbering continues after
        /// them, so new messages are not mistaken for old ones.
        /// </summary>
        /// <param name="sequence">Highest sequence that the server stored.</param>
        public void Synchronize(long sequence)
        {
            lock (_Lock)
            {
                if (_Disposed) return;
                if (sequence > _Last)
                {
                    _Last = sequence;
                    _Damaged++;
                    StartSegment(sequence + 1);
                }
                Acknowledge(sequence);
            }
        }

        /// <summary>
        /// Close the files.
        /// </summary>
        public void Dispose()
        {
            Dispose(true);
            GC.SuppressFinalize(this);
        }

        /// <summary>
        /// Close the files.
        /// </summary>
        /// <param name="disposing">Whether called from Dispose.</param>
        protected virtual void Dispose(bool disposing)
        {
            if (!disposing) return;
            lock (_Lock)
            {
                if (_Disposed) return;
                _Disposed = true;
                _Active?.Dispose();
                _Budget.Add(-_Segments.Values.Sum());
            }
        }

        private static string Header(long sequence, string json)
        {
            string number = sequence.ToString(CultureInfo.InvariantCulture);
            return number + " " + Fnv1a.Hex64(number + json) + " ";
        }

        private string DeliveryId(long sequence)
        {
            return _RunId + ":" + _LeaseEpoch.ToString(CultureInfo.InvariantCulture) + ":" + sequence.ToString(CultureInfo.InvariantCulture);
        }

        private string SegmentPath(long first)
        {
            return Path.Combine(_Folder, _Prefix + first.ToString("D19", CultureInfo.InvariantCulture) + _Suffix);
        }

        private void StartSegment(long first)
        {
            _Active?.Dispose();
            _Active = null;
            if (_Segments.ContainsKey(first)) _Budget.Add(-_Segments[first]);
            _Active = RunnerFiles.Create(SegmentPath(first), FileMode.Create);
            _ActiveFirst = first;
            _Segments[first] = 0;
        }

        private void DeleteDelivered()
        {
            List<long> firsts = _Segments.Keys.ToList();
            for (int i = 0; i + 1 < firsts.Count; i++)
            {
                // The active file stays, because its name keeps the numbering.
                if (firsts[i + 1] - 1 > _Acknowledged || firsts[i] == _ActiveFirst) continue;
                File.Delete(SegmentPath(firsts[i]));
                _Budget.Add(-_Segments[firsts[i]]);
                _Segments.Remove(firsts[i]);
            }
        }

        private void Scan()
        {
            string acknowledged = Path.Combine(_Folder, "acknowledged");
            long value;
            if (File.Exists(acknowledged) && Int64.TryParse(File.ReadAllText(acknowledged), NumberStyles.None, CultureInfo.InvariantCulture, out value)) _Acknowledged = value;

            List<long> firsts = new List<long>();
            foreach (string path in Directory.EnumerateFiles(_Folder, _Prefix + "*" + _Suffix))
            {
                string name = Path.GetFileName(path);
                if (Int64.TryParse(name.AsSpan(_Prefix.Length, name.Length - _Prefix.Length - _Suffix.Length), NumberStyles.None, CultureInfo.InvariantCulture, out value) && value > 0) firsts.Add(value);
            }
            firsts.Sort();
            foreach (long first in firsts) ScanSegment(first);
            if (firsts.Count > 0)
            {
                _Last = Math.Max(_Last, firsts[firsts.Count - 1] - 1);
                _ActiveFirst = firsts[firsts.Count - 1];
                _Active = RunnerFiles.Create(SegmentPath(_ActiveFirst), FileMode.Open);
            }
            // The acknowledgement can be ahead when the disk lost messages that the server has.
            if (_Acknowledged > _Last) Synchronize(_Acknowledged);

            for (long missing = _Acknowledged + 1; missing <= _Last; missing++)
            {
                if (_Entries.ContainsKey(missing)) continue;
                _Damaged++;
                RunnerTelemetryBatch lost = new RunnerTelemetryBatch { RunId = _RunId, LeaseEpoch = _LeaseEpoch, Sequence = missing, DeliveryId = DeliveryId(missing), Lost = true };
                _Entries[missing] = new RunnerSpoolEntry(missing, null, 0, 0, RunnerProtocol.Serialize(lost));
            }
            // Look at the last message even when it was acknowledged: a run that ended must never start again.
            string? tail = _Last > 0 ? ReadAfter(_Last - 1) : null;
            _Ended = tail != null && RunnerProtocol.Deserialize(tail) is RunnerRunCompleted;
            foreach (long key in _Entries.Keys.TakeWhile(k => k <= _Acknowledged).ToList()) _Entries.Remove(key);
            DeleteDelivered();
        }

        private void ScanSegment(long first)
        {
            string path = SegmentPath(first);
            byte[] bytes = File.ReadAllBytes(path);
            int start = 0;
            int validEnd = 0;
            while (start < bytes.Length)
            {
                int end = Array.IndexOf(bytes, (byte)'\n', start);
                if (end < 0) break;
                string line = Encoding.UTF8.GetString(bytes, start, end - start);
                int a = line.IndexOf(' ');
                int b = a < 0 ? -1 : line.IndexOf(' ', a + 1);
                long sequence;
                if (b > 0 && Int64.TryParse(line.AsSpan(0, a), NumberStyles.None, CultureInfo.InvariantCulture, out sequence) && sequence >= first
                    && String.Equals(line.Substring(0, b + 1), Header(sequence, line.Substring(b + 1)), StringComparison.Ordinal))
                {
                    _Entries[sequence] = new RunnerSpoolEntry(sequence, path, start + b + 1, end - start - b - 1, null);
                    _Last = Math.Max(_Last, sequence);
                    validEnd = end + 1;
                }
                start = end + 1;
            }
            if (validEnd < bytes.Length)
            {
                // What follows the last good line was never sent, because a message is sent only after it is written whole.
                using (FileStream stream = new FileStream(path, FileMode.Open, FileAccess.Write, FileShare.ReadWrite)) stream.SetLength(validEnd);
            }
            _Segments[first] = validEnd;
            _Budget.Add(validEnd);
        }
    }
}
