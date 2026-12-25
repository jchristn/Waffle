namespace Waffle.Telemetry
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;

    /// <summary>
    /// Gives every batch to several sinks at the same time. When one of them fails, the recorder sends the batch again and
    /// only the sinks that did not take it get it. The slowest sink sets the pace. Not for concurrent calls, which the
    /// recorder never makes.
    /// </summary>
    public sealed class FanOutTelemetrySink : ITelemetrySink
    {
        private readonly List<ITelemetrySink> _Sinks;
        private readonly HashSet<ITelemetrySink> _Took = new HashSet<ITelemetrySink>(ReferenceEqualityComparer.Instance);
        private IReadOnlyList<TelemetryRecord>? _Batch = null;

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="sinks">Sinks. Not null, at least one, none null.</param>
        /// <exception cref="ArgumentNullException">Sinks is null.</exception>
        /// <exception cref="ArgumentException">There are no sinks, or one is null.</exception>
        public FanOutTelemetrySink(IEnumerable<ITelemetrySink> sinks)
        {
            ArgumentNullException.ThrowIfNull(sinks);
            _Sinks = sinks.ToList();
            if (_Sinks.Count == 0) throw new ArgumentException("At least one sink is required.", nameof(sinks));
            if (_Sinks.Any(s => s == null)) throw new ArgumentException("A sink is null.", nameof(sinks));
        }

        /// <inheritdoc />
        /// <exception cref="AggregateException">One or more sinks failed.</exception>
        public async Task WriteAsync(IReadOnlyList<TelemetryRecord> records, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(records);
            if (!ReferenceEquals(records, _Batch))
            {
                _Batch = records;
                _Took.Clear();
            }
            await EachAsync(_Sinks.Where(s => !_Took.Contains(s)).ToList(), s => s.WriteAsync(records, token), true).ConfigureAwait(false);
            _Batch = null;
        }

        /// <inheritdoc />
        /// <exception cref="AggregateException">One or more sinks failed. The others were completed.</exception>
        public Task CompleteAsync(CancellationToken token)
        {
            return EachAsync(_Sinks, s => s.CompleteAsync(token), false);
        }

        private async Task EachAsync(List<ITelemetrySink> sinks, Func<ITelemetrySink, Task> call, bool remember)
        {
            List<Task> tasks = sinks.Select(s => Start(s, call)).ToList();
            List<Exception> failures = new List<Exception>();
            for (int i = 0; i < tasks.Count; i++)
            {
                try
                {
                    await tasks[i].ConfigureAwait(false);
                    if (remember) _Took.Add(sinks[i]);
                }
                catch (Exception ex) when (!(ex is OutOfMemoryException))
                {
                    // Any sink may throw anything; the others still get the batch, and the failure is passed on below.
                    failures.Add(ex);
                }
            }
            if (failures.Count > 0) throw new AggregateException(String.Join("; ", failures.Select(f => f.Message)), failures);
        }

        private static Task Start(ITelemetrySink sink, Func<ITelemetrySink, Task> call)
        {
            try
            {
                return call(sink);
            }
            catch (Exception ex) when (!(ex is OutOfMemoryException))
            {
                return Task.FromException(ex);
            }
        }
    }
}
