namespace Test.Consumer
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Telemetry;

    /// <summary>
    /// Keeps the records of a run, as a host does that stores them in its own database.
    /// </summary>
    internal sealed class HostTelemetrySink : ITelemetrySink
    {
        private readonly object _Lock = new object();
        private readonly List<TelemetryRecord> _Records = new List<TelemetryRecord>();
        private bool _Completed = false;

        internal bool Completed
        {
            get { lock (_Lock) return _Completed; }
        }

        internal List<TelemetryRecord> Records()
        {
            lock (_Lock) return _Records.ToList();
        }

        public Task WriteAsync(IReadOnlyList<TelemetryRecord> records, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(records);
            lock (_Lock) _Records.AddRange(records);
            return Task.CompletedTask;
        }

        public Task CompleteAsync(CancellationToken token)
        {
            lock (_Lock) _Completed = true;
            return Task.CompletedTask;
        }
    }
}
