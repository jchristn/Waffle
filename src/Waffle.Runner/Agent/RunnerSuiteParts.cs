namespace Waffle.Runner.Agent
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics;
    using System.Linq;
    using System.Security.Cryptography;
    using System.Text;
    using Waffle.Runner.Policy;
    using Waffle.Runner.Protocol;

    /// <summary>
    /// Suite files that the server sends in parts, until the offer that names them comes. They are held in memory, and every limit
    /// is checked before a part is kept. Thread safe.
    /// </summary>
    internal sealed class RunnerSuiteParts
    {
        /// <summary>
        /// Most bytes that wait for offers, over all runs: 128 MiB.
        /// </summary>
        internal const long MaxBytes = 2L * RunnerProtocol.MaxSuiteBytesPerRun;

        /// <summary>
        /// Most runs that parts wait for.
        /// </summary>
        internal const int MaxRuns = 64;

        private readonly object _Lock = new object();
        private readonly Dictionary<string, RunnerSuiteUpload> _Runs = new Dictionary<string, RunnerSuiteUpload>(StringComparer.Ordinal);
        private long _Bytes = 0;

        /// <summary>
        /// Bytes held now.
        /// </summary>
        internal long Bytes
        {
            get { lock (_Lock) return _Bytes; }
        }

        /// <summary>
        /// Keep a part. One that comes again takes the place of the earlier one, and one with another number of parts starts the file over.
        /// </summary>
        /// <param name="part">Part. Not null.</param>
        /// <returns>Null, or the error code to answer with. A run that is too large gives it once.</returns>
        internal string? Add(RunnerSuitePart part)
        {
            RunnerGuard.NotNull(part, nameof(part));
            byte[] content = Encoding.UTF8.GetBytes(part.Content);
            lock (_Lock)
            {
                RunnerSuiteUpload? run = _Runs.GetValueOrDefault(part.RunId);
                if (run != null && run.LeaseEpoch > part.LeaseEpoch) return RunnerErrorCodes.StaleLease;
                if (run != null && run.LeaseEpoch < part.LeaseEpoch)
                {
                    Remove(part.RunId);
                    run = null;
                }
                if (run == null)
                {
                    if (_Runs.Count >= MaxRuns) return RunnerErrorCodes.Busy;
                    _Runs[part.RunId] = run = new RunnerSuiteUpload(part.LeaseEpoch);
                }
                run.Touched = Stopwatch.GetTimestamp();
                if (run.TooLarge) return null;

                byte[]?[]? parts = run.Files.GetValueOrDefault(part.Name);
                bool over = parts != null && parts.Length != part.Count;
                long freed = parts == null ? 0 : over ? parts.Sum(p => (long)(p?.Length ?? 0)) : parts[part.Index]?.Length ?? 0;
                if (run.Bytes - freed + content.Length > RunnerProtocol.MaxSuiteBytesPerRun || parts == null && run.Files.Count >= RunnerProtocol.MaxSuiteFilesPerRun)
                {
                    _Bytes -= run.Bytes;
                    run.Bytes = 0;
                    run.Files.Clear();
                    run.TooLarge = true;
                    return RunnerErrorCodes.SuiteFilesTooLarge;
                }
                if (_Bytes - freed + content.Length > MaxBytes) return RunnerErrorCodes.Busy;
                if (parts == null || over) run.Files[part.Name] = parts = new byte[]?[part.Count];
                parts[part.Index] = content;
                run.Bytes += content.Length - freed;
                _Bytes += content.Length - freed;
                return null;
            }
        }

        /// <summary>
        /// Remove what came for a run and return it when it belongs to the lease.
        /// </summary>
        internal RunnerSuiteUpload? Take(string runId, long leaseEpoch)
        {
            RunnerGuard.Id(runId, nameof(runId));
            RunnerGuard.Range(leaseEpoch, 1, Int64.MaxValue, nameof(leaseEpoch));
            lock (_Lock)
            {
                RunnerSuiteUpload? run = _Runs.GetValueOrDefault(runId);
                // Parts of a newer lease wait for its own offer.
                if (run == null || run.LeaseEpoch > leaseEpoch) return null;
                Remove(runId);
                return run.LeaseEpoch == leaseEpoch ? run : null;
            }
        }

        /// <summary>
        /// Forget everything.
        /// </summary>
        internal void Clear()
        {
            lock (_Lock)
            {
                _Runs.Clear();
                _Bytes = 0;
            }
        }

        /// <summary>
        /// Forget the runs for which no part came for a time.
        /// </summary>
        /// <param name="limit">The time. More than zero.</param>
        /// <returns>Ids of these runs.</returns>
        internal List<string> Expire(TimeSpan limit)
        {
            RunnerGuard.Range(limit, TimeSpan.FromTicks(1), TimeSpan.MaxValue, nameof(limit));
            lock (_Lock)
            {
                List<string> ret = _Runs.Where(r => Stopwatch.GetElapsedTime(r.Value.Touched) > limit).Select(r => r.Key).ToList();
                foreach (string id in ret) Remove(id);
                return ret;
            }
        }

        /// <summary>
        /// Join the files that an offer names and compare them with their length and hash.
        /// </summary>
        /// <param name="refs">Files of the offer. Not null.</param>
        /// <param name="upload">What came for the lease, or null when nothing did.</param>
        /// <param name="files">The files in UTF-8 in the order of the offer. Empty when one is refused.</param>
        internal static RunnerDecision Join(IReadOnlyCollection<RunnerSuiteRef> refs, RunnerSuiteUpload? upload, out List<byte[]> files)
        {
            RunnerGuard.NoNulls(refs, nameof(refs));
            files = new List<byte[]>();
            if (upload != null && upload.TooLarge || refs.Sum(r => r.Bytes) > RunnerProtocol.MaxSuiteBytesPerRun)
                return RunnerDecision.Refuse(RunnerErrorCodes.SuiteFilesTooLarge, "The suite files of the run are larger than 64 MiB, or more than 512.");
            foreach (RunnerSuiteRef file in refs)
            {
                byte[]?[]? parts = upload?.Files.GetValueOrDefault(file.Name);
                string? problem = parts == null ? "did not arrive" : parts.Any(p => p == null) ? "arrived without part " + (Array.IndexOf(parts, null) + 1) + " of " + parts.Length : null;
                if (problem == null)
                {
                    byte[] text = Joined(parts!);
                    if (!Matches(file, text)) problem = "is not the one that the offer describes";
                    files.Add(text);
                }
                if (problem == null) continue;
                files.Clear();
                return RunnerDecision.Refuse(RunnerErrorCodes.SuiteFilesIncomplete, "The suite file '" + file.Name + "' " + problem + ".", null, true);
            }
            return RunnerDecision.Allow;
        }

        internal static bool Matches(RunnerSuiteRef file, byte[] text)
        {
            RunnerGuard.NotNull(file, nameof(file));
            RunnerGuard.NotNull(text, nameof(text));
            return text.Length == file.Bytes && String.Equals(Convert.ToHexString(SHA256.HashData(text)), file.Sha256, StringComparison.OrdinalIgnoreCase);
        }

        private static byte[] Joined(byte[]?[] parts)
        {
            byte[] ret = new byte[parts.Sum(p => p!.Length)];
            int at = 0;
            foreach (byte[]? part in parts)
            {
                part!.CopyTo(ret, at);
                at += part.Length;
            }
            return ret;
        }

        private void Remove(string runId)
        {
            if (_Runs.Remove(runId, out RunnerSuiteUpload? run)) _Bytes -= run.Bytes;
        }
    }
}
