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
        private const string _KeysFile = "keys";
        private const long _MaxGap = 1000000;
        private readonly object _Lock = new object();
        private readonly string _Folder;
        private readonly string _RunId;
        private readonly long _LeaseEpoch;
        private readonly RunnerSpoolBudget _Budget;
        private readonly RunnerSecrets _Secrets;
        private readonly long _SegmentBytes;
        private readonly SortedDictionary<long, RunnerSpoolEntry> _Entries = new SortedDictionary<long, RunnerSpoolEntry>();
        private readonly SortedDictionary<long, long> _Segments = new SortedDictionary<long, long>();
        private readonly HashSet<string> _Keys = new HashSet<string>(StringComparer.Ordinal);
        private long _KeyedUpTo = 0;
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
        /// Whether a message with this key was written, in this or an earlier process.
        /// </summary>
        /// <param name="key">Key. Not null.</param>
        /// <returns>True when it was.</returns>
        /// <exception cref="ArgumentNullException">Key is null.</exception>
        public bool HasKey(string key)
        {
            ArgumentNullException.ThrowIfNull(key);
            lock (_Lock) return _Keys.Contains(key);
        }

        /// <summary>
        /// Number a message and write it. Known secrets are removed from its texts first, except from telemetry batches,
        /// whose records were cleaned when they were made.
        /// </summary>
        /// <param name="message">Message. Not null. Its run, lease and sequence are set here.</param>
        /// <returns>The sequence.</returns>
        /// <exception cref="ArgumentNullException">Message is null.</exception>
        /// <exception cref="InvalidOperationException">The run has already ended.</exception>
        /// <exception cref="IOException">The message could not be written. The spool is unchanged.</exception>
        /// <exception cref="ObjectDisposedException">The spool is closed.</exception>
        public long Append(RunnerSequencedMessage message)
        {
            return Append(message, null);
        }

        /// <summary>
        /// Number a message and write it, together with keys that HasKey then knows, also after a restart.
        /// </summary>
        /// <param name="message">Message, as for the other overload. Not null.</param>
        /// <param name="keys">Keys of 1 to 64 letters, digits, _ or -, or null.</param>
        /// <returns>The sequence.</returns>
        /// <exception cref="ArgumentException">A key is invalid.</exception>
        /// <exception cref="InvalidOperationException">The run has already ended.</exception>
        /// <exception cref="IOException">The message could not be written. The spool is unchanged.</exception>
        /// <exception cref="ObjectDisposedException">The spool is closed.</exception>
        public long Append(RunnerSequencedMessage message, IReadOnlyCollection<string>? keys)
        {
            ArgumentNullException.ThrowIfNull(message);
            if (keys != null) RunnerGuard.NoNulls(keys, nameof(keys));
            lock (_Lock)
            {
                ObjectDisposedException.ThrowIf(_Disposed, this);
                if (_Ended) throw new InvalidOperationException("Run " + _RunId + " has already ended.");
                if (keys != null) foreach (string key in keys) RunnerGuard.Id(key, nameof(keys));
                message.RunId = _RunId;
                message.LeaseEpoch = _LeaseEpoch;
                message.Sequence = _Last + 1;
                message.DeliveryId = DeliveryId(message.Sequence);
                // The text fields only: names and ids are not secrets, and the message must stay readable. Records were cleaned before.
                if (message is RunnerRunStateMessage state) state.Message = Clean(state.Message);
                if (message is RunnerRunCompleted end) end.Reason = Clean(end.Reason);
                string json = RunnerProtocol.Serialize(message);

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
                    WriteKeys(message.Sequence, keys);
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
                if (keys != null) _Keys.UnionWith(keys);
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
                if (_Disposed || sequence < 0 || sequence > RunnerProtocol.MaxSequence || !_Entries.TryGetValue(sequence + 1, out entry)) return null;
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
        /// <param name="sequence">Sequence that the server stored. Any value is valid.</param>
        /// <returns>True when something new was acknowledged.</returns>
        public bool Acknowledge(long sequence)
        {
            lock (_Lock)
            {
                long upTo = Math.Min(sequence, _Last);
                if (_Disposed || upTo <= _Acknowledged) return false;
                foreach (long key in _Entries.Keys.TakeWhile(k => k <= upTo).ToList()) _Entries.Remove(key);
                _Acknowledged = upTo;
                try
                {
                    // Noted before the files go: without the note, the next start would take the missing messages for damaged ones.
                    RunnerFiles.WriteAtomic(Path.Combine(_Folder, "acknowledged"), upTo.ToString(CultureInfo.InvariantCulture), false);
                    DeleteDelivered();
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                    // The server has the messages, which is what counts. The files are tried again with the next acknowledgement.
                }
                return true;
            }
        }

        /// <summary>
        /// Accept what the server has after a reconnect. When it has messages that this disk lost, numbering continues after
        /// them, so new messages are not mistaken for old ones.
        /// </summary>
        /// <param name="sequence">Highest sequence that the server stored. 0 to RunnerProtocol.MaxSequence.</param>
        public void Synchronize(long sequence)
        {
            RunnerGuard.Range(sequence, 0, RunnerProtocol.MaxSequence, nameof(sequence));
            lock (_Lock)
            {
                if (_Disposed) return;
                if (sequence > _Last)
                {
                    _Last = sequence;
                    _Damaged++;
                    StartSegment(sequence + 1);
                    ReadKeys(Array.Empty<long>());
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

        private string? Clean(string? text)
        {
            return text == null ? null : _Secrets.Scrub(text);
        }

        // Written before the message, with the sequence number the message will have. After a crash the keys count only when
        // the message was written too, so a key is never known without its record or the other way round.
        private void WriteKeys(long sequence, IReadOnlyCollection<string>? keys)
        {
            // A line without keys takes back the one of a message that was never written.
            if ((keys == null || keys.Count < 1) && _KeyedUpTo < sequence) return;
            using (FileStream stream = RunnerFiles.Create(Path.Combine(_Folder, _KeysFile), FileMode.Append))
            {
                // Starts a line of its own even when a crash cut off the one before.
                byte[] line = Encoding.ASCII.GetBytes("\n" + sequence.ToString(CultureInfo.InvariantCulture) + (keys == null ? "" : String.Concat(keys.Select(k => " " + k))) + " .\n");
                stream.Write(line, 0, line.Length);
                stream.Flush(true);
            }
            _KeyedUpTo = sequence;
        }

        private void ReadKeys(IReadOnlyCollection<long> lost)
        {
            string path = Path.Combine(_Folder, _KeysFile);
            if (!File.Exists(path)) return;
            Dictionary<long, string[]> lines = new Dictionary<long, string[]>();
            foreach (string line in File.ReadAllLines(path))
            {
                string[] parts = line.Split(' ');
                long sequence;
                if (parts.Length < 2 || parts[parts.Length - 1] != "." || !Int64.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out sequence)) continue;
                lines[sequence] = parts;
                _KeyedUpTo = Math.Max(_KeyedUpTo, sequence);
            }
            foreach (KeyValuePair<long, string[]> line in lines)
                if (line.Key <= _Last && !lost.Contains(line.Key)) _Keys.UnionWith(line.Value.Skip(1).Take(line.Value.Length - 2));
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
            if (File.Exists(acknowledged) && Int64.TryParse(File.ReadAllText(acknowledged), NumberStyles.None, CultureInfo.InvariantCulture, out value)) _Acknowledged = Math.Min(value, RunnerProtocol.MaxSequence);

            List<long> firsts = new List<long>();
            foreach (string path in Directory.EnumerateFiles(_Folder, _Prefix + "*" + _Suffix))
            {
                string name = Path.GetFileName(path);
                if (Int64.TryParse(name.AsSpan(_Prefix.Length, name.Length - _Prefix.Length - _Suffix.Length), NumberStyles.None, CultureInfo.InvariantCulture, out value) && value > 0 && value <= RunnerProtocol.MaxSequence) firsts.Add(value);
            }
            firsts.Sort();
            for (int i = 0; i < firsts.Count; i++)
            {
                // Numbers have no gaps, so a file this far ahead has a damaged name. It stays on the disk, unread.
                if (firsts[i] - Math.Max(_Acknowledged, _Last) > _MaxGap)
                {
                    _Damaged += firsts.Count - i;
                    firsts.RemoveRange(i, firsts.Count - i);
                    break;
                }
                ScanSegment(firsts[i]);
            }
            if (firsts.Count > 0)
            {
                _Last = Math.Max(_Last, firsts[firsts.Count - 1] - 1);
                _ActiveFirst = firsts[firsts.Count - 1];
                _Active = RunnerFiles.Create(SegmentPath(_ActiveFirst), FileMode.Open);
            }
            // The acknowledgement can be ahead when the disk lost messages that the server has.
            if (_Acknowledged > _Last) Synchronize(_Acknowledged);

            HashSet<long> gone = new HashSet<long>();
            for (long missing = _Acknowledged + 1; missing <= _Last; missing++)
            {
                if (_Entries.ContainsKey(missing)) continue;
                _Damaged++;
                gone.Add(missing);
                RunnerTelemetryBatch lost = new RunnerTelemetryBatch { RunId = _RunId, LeaseEpoch = _LeaseEpoch, Sequence = missing, DeliveryId = DeliveryId(missing), Lost = true };
                _Entries[missing] = new RunnerSpoolEntry(missing, null, 0, 0, RunnerProtocol.Serialize(lost));
            }
            // Look at the last message even when it was acknowledged: a run that ended must never start again.
            string? tail = _Last > 0 ? ReadAfter(_Last - 1) : null;
            _Ended = tail != null && RunnerProtocol.Deserialize(tail) is RunnerRunCompleted;
            foreach (long key in _Entries.Keys.TakeWhile(k => k <= _Acknowledged).ToList()) _Entries.Remove(key);
            DeleteDelivered();
            ReadKeys(gone);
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
                if (b > 0 && Int64.TryParse(line.AsSpan(0, a), NumberStyles.None, CultureInfo.InvariantCulture, out sequence) && sequence >= first && sequence <= RunnerProtocol.MaxSequence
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
