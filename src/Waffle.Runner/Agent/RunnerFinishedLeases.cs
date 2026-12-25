namespace Waffle.Runner.Agent
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Text.Json;
    using Waffle.Runner.Protocol;
    using Waffle.Runner.Security;

    /// <summary>
    /// The last leases that ended, in finished.json. Thread safe.
    /// </summary>
    internal sealed class RunnerFinishedLeases
    {
        private const int _Max = 2000;
        private readonly object _Lock = new object();
        private readonly string _File;
        private readonly List<RunnerFinishedLease> _Leases;

        internal RunnerFinishedLeases(string folder)
        {
            _File = Path.Combine(RunnerGuard.Text(folder, 4096, nameof(folder)), "finished.json");
            _Leases = Read(_File);
        }

        internal long HighestEpoch(string runId)
        {
            lock (_Lock)
            {
                RunnerFinishedLease? lease = _Leases.FirstOrDefault(l => String.Equals(l.RunId, runId, StringComparison.Ordinal));
                return lease == null ? 0 : lease.LeaseEpoch;
            }
        }

        internal void Add(string runId, long leaseEpoch)
        {
            lock (_Lock)
            {
                long highest = Math.Max(leaseEpoch, HighestEpoch(runId));
                _Leases.RemoveAll(l => String.Equals(l.RunId, runId, StringComparison.Ordinal));
                _Leases.Add(new RunnerFinishedLease { RunId = runId, LeaseEpoch = highest });
                if (_Leases.Count > _Max) _Leases.RemoveRange(0, _Leases.Count - _Max);
                RunnerFiles.WriteAtomic(_File, JsonSerializer.Serialize(_Leases, RunnerStorageJsonContext.Default.ListRunnerFinishedLease), true);
            }
        }

        private static List<RunnerFinishedLease> Read(string file)
        {
            if (!File.Exists(file)) return new List<RunnerFinishedLease>();
            try
            {
                List<RunnerFinishedLease> leases = JsonSerializer.Deserialize(File.ReadAllText(file), RunnerStorageJsonContext.Default.ListRunnerFinishedLease) ?? new List<RunnerFinishedLease>();
                return leases.Where(l => l != null).ToList();
            }
            catch (Exception ex) when (ex is JsonException || ex is ArgumentException)
            {
                // Losing the list costs at most a repeated run that the server asked for twice.
                return new List<RunnerFinishedLease>();
            }
        }
    }
}
