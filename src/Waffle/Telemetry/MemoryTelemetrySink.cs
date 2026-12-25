namespace Waffle.Telemetry
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;

    /// <summary>
    /// Keeps records in memory, for tests and for hosts that read them right after a run. Thread safe.
    /// </summary>
    public sealed class MemoryTelemetrySink : ITelemetrySink
    {
        private readonly object _Lock = new object();
        private readonly List<TelemetryRecord> _Records = new List<TelemetryRecord>();
        private readonly int _MaxRecords;
        private bool _Completed = false;

        /// <summary>
        /// Whether the run has ended.
        /// </summary>
        public bool Completed
        {
            get { lock (_Lock) return _Completed; }
        }

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="maxRecords">Most records to keep. Default 1,000,000, minimum 1. Further records are refused, which the
        /// recorder reports as lost.</param>
        /// <exception cref="ArgumentOutOfRangeException">Limit is below 1.</exception>
        public MemoryTelemetrySink(int maxRecords = 1000000)
        {
            _MaxRecords = Guard.Range(maxRecords, 1, Int32.MaxValue, nameof(maxRecords))!.Value;
        }

        /// <summary>
        /// A copy of the list of records received so far, in order. Work that has children appears twice: when it begins,
        /// with status Running, and when it ends.
        /// </summary>
        /// <returns>Records.</returns>
        public List<TelemetryRecord> Records()
        {
            lock (_Lock) return new List<TelemetryRecord>(_Records);
        }

        /// <inheritdoc />
        public Task WriteAsync(IReadOnlyList<TelemetryRecord> records, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(records);
            token.ThrowIfCancellationRequested();
            lock (_Lock)
            {
                if (_Records.Count + records.Count > _MaxRecords) throw new InvalidOperationException("The memory sink holds at most " + _MaxRecords + " records.");
                _Records.AddRange(records);
            }
            return Task.CompletedTask;
        }

        /// <inheritdoc />
        public Task CompleteAsync(CancellationToken token)
        {
            lock (_Lock) _Completed = true;
            return Task.CompletedTask;
        }
    }
}
