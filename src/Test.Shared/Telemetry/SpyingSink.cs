namespace Test.Shared.Telemetry
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Telemetry;

    /// <summary>
    /// Looks around before each delivery and passes it on. The first deliveries are slow, so that records wait on disk.
    /// </summary>
    public sealed class SpyingSink : ITelemetrySink
    {
        private readonly ITelemetrySink _Next;
        private readonly Action _Look;
        private int _Calls = 0;

        /// <summary>
        /// Instantiate the sink.
        /// </summary>
        /// <param name="next">Sink that stores the records. Not null.</param>
        /// <param name="look">Called before each delivery. Not null.</param>
        public SpyingSink(ITelemetrySink next, Action look)
        {
            ArgumentNullException.ThrowIfNull(next);
            ArgumentNullException.ThrowIfNull(look);
            _Next = next;
            _Look = look;
        }

        /// <inheritdoc />
        public async Task WriteAsync(IReadOnlyList<TelemetryRecord> records, CancellationToken token)
        {
            if (Interlocked.Increment(ref _Calls) < 20) await Task.Delay(20, token).ConfigureAwait(false);
            _Look();
            await _Next.WriteAsync(records, token).ConfigureAwait(false);
        }

        /// <inheritdoc />
        public Task CompleteAsync(CancellationToken token)
        {
            return _Next.CompleteAsync(token);
        }
    }
}
