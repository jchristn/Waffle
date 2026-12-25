namespace Waffle.Server.Core.Runs
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Journaling;
    using Waffle.Reporting;
    using StoredEntry = Waffle.Server.Core.Models.RunJournalEntry;

    /// <summary>
    /// Keeps the journal of a run in the database, so that a paused or interrupted run continues where it stopped.
    /// </summary>
    public sealed class RunJournalStore : IRunJournal
    {
        private readonly RunExecution _Execution;
        private readonly bool _CaptureContent;
        private readonly Action _Lost;
        private long _Count = 0;
        private int _IsLost = 0;

        /// <summary>
        /// Whether another attempt took over the run, so nothing of this one counts any more.
        /// </summary>
        public bool Lost
        {
            get { return Volatile.Read(ref _IsLost) != 0; }
        }

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="execution">Execution.</param>
        /// <param name="captureContent">Whether evidence and error texts may be stored.</param>
        /// <param name="lost">Called once when another attempt took over the run.</param>
        public RunJournalStore(RunExecution execution, bool captureContent, Action lost)
        {
            _Execution = Require.NotNull(execution, nameof(execution));
            _CaptureContent = captureContent;
            _Lost = Require.NotNull(lost, nameof(lost));
        }

        /// <inheritdoc />
        public async Task AppendAsync(RunJournalEntry entry, CancellationToken token)
        {
            Require.NotNull(entry, nameof(entry));
            string document = RunJournalJson.Serialize(entry);
            if (!_CaptureContent && entry.Result != null)
            {
                RunJournalEntry copy = RunJournalJson.Deserialize(document);
                copy.Transcript = null;
                ServerRunExecutor.RemoveContent(copy.Result!);
                document = RunJournalJson.Serialize(copy);
            }
            StoredEntry stored = new StoredEntry
            {
                Kind = ServerJson.EnumText(entry.Kind),
                EntryKey = _Execution.Run.Epoch.ToString(CultureInfo.InvariantCulture) + "-" + Interlocked.Increment(ref _Count).ToString(CultureInfo.InvariantCulture),
                Document = document
            };
            if (await _Execution.JournalAsync(new List<StoredEntry> { stored }, token).ConfigureAwait(false)) return;
            if (Interlocked.Exchange(ref _IsLost, 1) == 0) _Lost();
        }

        /// <summary>
        /// Read what earlier attempts finished. Trials that ended with an error are left out, so they run again: a run is
        /// often continued because the endpoint was away.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Entries, oldest first. Empty when the run has no plan yet.</returns>
        public async Task<List<RunJournalEntry>> ReadAsync(CancellationToken token)
        {
            List<RunJournalEntry> ret = new List<RunJournalEntry>();
            bool planned = false;
            foreach (StoredEntry stored in await _Execution.ReadJournalAsync(token).ConfigureAwait(false))
            {
                RunJournalEntry entry = RunJournalJson.Deserialize(stored.Document);
                if (entry.Kind == RunJournalEntryKindEnum.Trial && entry.Result?.Status == TrialStatusEnum.Error) continue;
                planned |= entry.Kind == RunJournalEntryKindEnum.Plan;
                ret.Add(entry);
            }
            return planned ? ret : new List<RunJournalEntry>();
        }
    }
}
