namespace Test.Shared.Runs
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Journaling;

    /// <summary>
    /// A journal in memory that can fail after a number of entries.
    /// </summary>
    public sealed class MemoryJournal : IRunJournal
    {
        private readonly object _Lock = new object();
        private readonly int _FailAfter;
        private readonly Func<Exception> _Failure;

        /// <summary>
        /// Entries as JSON lines.
        /// </summary>
        public List<string> Lines { get; } = new List<string>();

        /// <summary>
        /// Called after each entry with the number of entries, or null.
        /// </summary>
        public Action<int>? Appended { get; set; }

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="failAfter">Entries stored before every further one fails.</param>
        /// <param name="failure">Creates what is thrown then, or null for a full disk.</param>
        public MemoryJournal(int failAfter = Int32.MaxValue, Func<Exception>? failure = null)
        {
            _Failure = failure ?? (() => new IOException("disk full"));
            _FailAfter = failAfter;
        }

        /// <inheritdoc />
        public Task AppendAsync(RunJournalEntry entry, CancellationToken token)
        {
            int count;
            lock (_Lock)
            {
                if (Lines.Count >= _FailAfter) throw _Failure();
                Lines.Add(RunJournalJson.Serialize(entry));
                count = Lines.Count;
            }
            Appended?.Invoke(count);
            return Task.CompletedTask;
        }

        /// <inheritdoc />
        public Task<List<RunJournalEntry>> ReadAsync(CancellationToken token)
        {
            lock (_Lock) return Task.FromResult(Lines.ConvertAll(RunJournalJson.Deserialize));
        }
    }
}
