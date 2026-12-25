namespace Test.Consumer
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Journaling;

    /// <summary>
    /// Keeps the progress of a run where the host wants it.
    /// </summary>
    internal sealed class HostJournal : IRunJournal
    {
        private readonly object _Lock = new object();
        private readonly List<RunJournalEntry> _Entries = new List<RunJournalEntry>();

        public Task AppendAsync(RunJournalEntry entry, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(entry);
            lock (_Lock) _Entries.Add(entry);
            return Task.CompletedTask;
        }

        public Task<List<RunJournalEntry>> ReadAsync(CancellationToken token)
        {
            lock (_Lock) return Task.FromResult(_Entries.ToList());
        }
    }
}
