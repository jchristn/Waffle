namespace Test.Shared.Telemetry
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Telemetry;

    /// <summary>
    /// A sink that runs a function before it stores a batch in memory.
    /// </summary>
    public sealed class ScriptedSink : ITelemetrySink
    {
        private readonly Func<int, CancellationToken, Task> _Before;
        private readonly MemoryTelemetrySink _Memory = new MemoryTelemetrySink();
        private int _Calls = 0;

        /// <summary>
        /// Calls to WriteAsync so far.
        /// </summary>
        public int Calls
        {
            get { return Volatile.Read(ref _Calls); }
        }

        /// <summary>
        /// Whether CompleteAsync was called.
        /// </summary>
        public bool Completed
        {
            get { return _Memory.Completed; }
        }

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="before">Called with the zero-based call number. Not null.</param>
        public ScriptedSink(Func<int, CancellationToken, Task> before)
        {
            ArgumentNullException.ThrowIfNull(before);
            _Before = before;
        }

        /// <summary>
        /// Records received.
        /// </summary>
        /// <returns>Records.</returns>
        public List<TelemetryRecord> Records()
        {
            return _Memory.Records();
        }

        /// <inheritdoc />
        public async Task WriteAsync(IReadOnlyList<TelemetryRecord> records, CancellationToken token)
        {
            await _Before(Interlocked.Increment(ref _Calls) - 1, token).ConfigureAwait(false);
            await _Memory.WriteAsync(records, token).ConfigureAwait(false);
        }

        /// <inheritdoc />
        public Task CompleteAsync(CancellationToken token)
        {
            return _Memory.CompleteAsync(token);
        }
    }
}
