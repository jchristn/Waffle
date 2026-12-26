namespace Waffle.Runner.Agent
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Text.Json;
    using Waffle.Hashing;
    using Waffle.Runner.Execution;
    using Waffle.Runner.Protocol;
    using Waffle.Runner.Security;

    /// <summary>
    /// Journals of runs that ended before they were complete, so that a later lease of the same run continues instead of paying for
    /// the finished trials again. The oldest are deleted when there are too many, they are too large or too old. Thread safe.
    /// </summary>
    public sealed class RunnerKeptRuns
    {
        /// <summary>
        /// Most runs that are kept.
        /// </summary>
        public const int MaxRuns = 50;

        /// <summary>
        /// How long a run is kept.
        /// </summary>
        public static readonly TimeSpan MaxAge = TimeSpan.FromDays(30);
        private const string _FileName = "kept.json";
        private const string _NewSuffix = ".new";
        private readonly object _Lock = new object();
        private readonly string _Root;
        private readonly string _RunnerId;
        private readonly Dictionary<string, RunnerKeptFile> _Runs = new Dictionary<string, RunnerKeptFile>(StringComparer.Ordinal);

        /// <summary>
        /// Read what is kept in a folder of a runner. What is damaged is deleted.
        /// </summary>
        /// <param name="folder">Folder of the runner. Not empty.</param>
        /// <param name="runnerId">Enrollment whose runs count. Those of another one are left alone.</param>
        /// <exception cref="ArgumentException">An argument is invalid.</exception>
        public RunnerKeptRuns(string folder, string runnerId)
        {
            _Root = Path.Combine(RunnerGuard.Text(folder, 4096, nameof(folder)), "kept");
            _RunnerId = RunnerGuard.Id(runnerId, nameof(runnerId));
            RunnerFiles.EnsureFolder(_Root);
            foreach (string item in Directory.EnumerateDirectories(_Root).ToList())
            {
                // One that ends like this was never finished. Its run still has the originals.
                RunnerKeptFile? file = item.EndsWith(_NewSuffix, StringComparison.Ordinal) ? null : Read(item);
                if (file == null) RunnerFolders.TryDelete(item);
                else if (String.Equals(file.RunnerId, _RunnerId, StringComparison.Ordinal)) _Runs[file.RunId] = file;
            }
        }

        /// <summary>
        /// The runs, newest first.
        /// </summary>
        /// <returns>Runs.</returns>
        public List<RunnerKeptRun> List()
        {
            lock (_Lock) return _Runs.Values.OrderByDescending(r => r.KeptUtc).Select(r => new RunnerKeptRun { RunId = r.RunId, LeaseEpoch = r.LeaseEpoch }).ToList();
        }

        /// <summary>
        /// Keep the journals of a run in place of any older ones. Without journals nothing changes.
        /// </summary>
        /// <param name="file">What to remember. Not null.</param>
        /// <param name="workFolder">Folder with the journals. It may be missing.</param>
        /// <param name="maxBytes">Most bytes of all kept runs together, 0 or more.</param>
        /// <exception cref="IOException">They could not be copied. The originals are untouched.</exception>
        public void Keep(RunnerKeptFile file, string workFolder, long maxBytes)
        {
            RunnerGuard.NotNull(file, nameof(file));
            RunnerGuard.Text(workFolder, 4096, nameof(workFolder));
            RunnerGuard.Range(maxBytes, 0, Int64.MaxValue, nameof(maxBytes));
            if (!RunnerJournalFiles.Exist(workFolder)) return;
            lock (_Lock)
            {
                string folder = FolderOf(file.RunId);
                string fresh = folder + _NewSuffix;
                Delete(fresh);
                RunnerFiles.EnsureFolder(fresh);
                RunnerJournalFiles.Copy(workFolder, fresh);
                RunnerFiles.WriteAtomic(Path.Combine(fresh, _FileName), JsonSerializer.Serialize(file, RunnerStorageJsonContext.Default.RunnerKeptFile), true);
                Delete(folder);
                Directory.Move(fresh, folder);
                _Runs[file.RunId] = file;
                Trim(maxBytes);
            }
        }

        /// <summary>
        /// Copy the journals of a run to its new work folder. They stay here until the run is complete.
        /// </summary>
        /// <param name="runId">Run. Not null.</param>
        /// <param name="leaseEpoch">The new lease. Only older leases are used.</param>
        /// <param name="workFolder">New work folder.</param>
        /// <returns>What was remembered, or null when there is nothing to continue.</returns>
        /// <exception cref="IOException">They could not be copied.</exception>
        public RunnerKeptFile? CopyTo(string runId, long leaseEpoch, string workFolder)
        {
            RunnerGuard.Id(runId, nameof(runId));
            RunnerGuard.Range(leaseEpoch, 1, Int64.MaxValue, nameof(leaseEpoch));
            RunnerGuard.Text(workFolder, 4096, nameof(workFolder));
            lock (_Lock)
            {
                RunnerKeptFile? file;
                string folder = FolderOf(runId);
                if (!_Runs.TryGetValue(runId, out file) || file.LeaseEpoch >= leaseEpoch) return null;
                if (!RunnerJournalFiles.Exist(folder))
                {
                    // Deleted by hand.
                    _Runs.Remove(runId);
                    return null;
                }
                RunnerFiles.EnsureFolder(workFolder);
                RunnerJournalFiles.Copy(folder, workFolder);
                return file;
            }
        }

        /// <summary>
        /// Whether the journals of a run are here.
        /// </summary>
        /// <param name="runId">Run. Not null.</param>
        /// <returns>True when they are.</returns>
        public bool Has(string runId)
        {
            RunnerGuard.NotNull(runId, nameof(runId));
            lock (_Lock) return _Runs.ContainsKey(runId);
        }

        /// <summary>
        /// Delete the journals of a run, because it is complete or gone.
        /// </summary>
        /// <param name="runId">Run. It may be unknown.</param>
        public void Forget(string runId)
        {
            RunnerGuard.Id(runId, nameof(runId));
            lock (_Lock) if (_Runs.Remove(runId)) RunnerFolders.TryDelete(FolderOf(runId));
        }

        private static void Delete(string folder)
        {
            string? problem = RunnerFolders.TryDelete(folder);
            if (problem != null) throw new IOException(problem);
        }

        private static RunnerKeptFile? Read(string folder)
        {
            try
            {
                return JsonSerializer.Deserialize(File.ReadAllText(Path.Combine(folder, _FileName)), RunnerStorageJsonContext.Default.RunnerKeptFile);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is JsonException || ex is ArgumentException)
            {
                return null;
            }
        }

        private string FolderOf(string runId)
        {
            return Path.Combine(_Root, Fnv1a.Hex64(runId));
        }

        private void Trim(long maxBytes)
        {
            long bytes = 0;
            int count = 0;
            foreach (RunnerKeptFile file in _Runs.Values.OrderByDescending(r => r.KeptUtc).ToList())
            {
                string folder = FolderOf(file.RunId);
                bytes += Directory.Exists(folder) ? new DirectoryInfo(folder).EnumerateFiles().Sum(f => f.Length) : 0;
                count++;
                if (count <= MaxRuns && bytes <= maxBytes && DateTime.UtcNow - file.KeptUtc <= MaxAge) continue;
                _Runs.Remove(file.RunId);
                RunnerFolders.TryDelete(folder);
            }
        }
    }
}
