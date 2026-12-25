namespace Waffle.Runner.Execution
{
    using System;
    using System.Collections.Generic;
    using System.ComponentModel;
    using System.Diagnostics;
    using System.IO;
    using System.Linq;
    using System.Text.Json;
    using Waffle.Runner.Logging;
    using Waffle.Runner.Protocol;
    using Waffle.Runner.Security;
    using Waffle.Subjects;

    /// <summary>
    /// Remembers on disk the processes that runs started, so that the next start of the runner can stop those that a crash
    /// left behind. A process is stopped only when its id, name and start time all match. Thread safe.
    /// </summary>
    public class RunnerProcessLedger : IProcessObserver
    {
        private readonly object _Lock = new object();
        private readonly string _File;
        private readonly IRunnerLog _Log;
        private readonly Dictionary<int, RunnerProcessEntry> _Entries = new Dictionary<int, RunnerProcessEntry>();

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="folder">Runner folder. Not empty.</param>
        /// <param name="log">Log. Not null.</param>
        /// <exception cref="ArgumentException">Folder is empty.</exception>
        /// <exception cref="ArgumentNullException">Log is null.</exception>
        public RunnerProcessLedger(string folder, IRunnerLog log)
        {
            _File = Path.Combine(RunnerGuard.Text(folder, 4096, nameof(folder)), "processes.json");
            _Log = RunnerGuard.NotNull(log, nameof(log));
        }

        /// <summary>
        /// Stop the processes that an earlier runner process left behind, with their children.
        /// </summary>
        /// <returns>How many were stopped.</returns>
        public int StopLeftovers()
        {
            int stopped = 0;
            lock (_Lock)
            {
                if (!File.Exists(_File)) return 0;
                List<RunnerProcessEntry> old;
                try
                {
                    old = JsonSerializer.Deserialize(File.ReadAllText(_File), RunnerStorageJsonContext.Default.ListRunnerProcessEntry) ?? new List<RunnerProcessEntry>();
                }
                catch (Exception ex) when (ex is JsonException || ex is ArgumentException || ex is IOException)
                {
                    _Log.Write(RunnerLogLevelEnum.Warning, "The list of processes cannot be read, so none are stopped: " + ex.Message);
                    old = new List<RunnerProcessEntry>();
                }
                foreach (RunnerProcessEntry entry in old.Where(e => e != null)) if (Stop(entry)) stopped++;
                File.Delete(_File);
            }
            return stopped;
        }

        /// <inheritdoc />
        public void Started(Process process)
        {
            ArgumentNullException.ThrowIfNull(process);
            try
            {
                lock (_Lock)
                {
                    _Entries[process.Id] = new RunnerProcessEntry { Id = process.Id, Name = process.ProcessName, StartedUtc = process.StartTime.ToUniversalTime() };
                    Save();
                }
            }
            catch (Exception ex) when (ex is InvalidOperationException || ex is Win32Exception || ex is ArgumentException || ex is IOException || ex is UnauthorizedAccessException)
            {
                // It ended already, or the file cannot be written. Neither may stop the run.
                _Log.Write(RunnerLogLevelEnum.Debug, "A process was not recorded: " + ex.Message);
            }
        }

        /// <inheritdoc />
        public void Ended(int processId)
        {
            if (processId < 1) return;
            try
            {
                lock (_Lock) if (_Entries.Remove(processId)) Save();
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                _Log.Write(RunnerLogLevelEnum.Debug, "The list of processes was not written: " + ex.Message);
            }
        }

        private void Save()
        {
            RunnerFiles.WriteAtomic(_File, JsonSerializer.Serialize(_Entries.Values.ToList(), RunnerStorageJsonContext.Default.ListRunnerProcessEntry), false);
        }

        private bool Stop(RunnerProcessEntry entry)
        {
            try
            {
                using (Process process = Process.GetProcessById(entry.Id))
                {
                    if (!String.Equals(process.ProcessName, entry.Name, StringComparison.Ordinal) || Math.Abs((process.StartTime.ToUniversalTime() - entry.StartedUtc).TotalSeconds) > 2) return false;
                    process.Kill(true);
                    _Log.Write(RunnerLogLevelEnum.Info, "Stopped process " + entry.Id.ToString(System.Globalization.CultureInfo.InvariantCulture) + " (" + entry.Name + "), which an earlier runner left behind.");
                    return true;
                }
            }
            catch (Exception ex) when (ex is ArgumentException || ex is InvalidOperationException || ex is Win32Exception || ex is NotSupportedException)
            {
                // It is gone, or belongs to someone else.
                return false;
            }
        }
    }
}
