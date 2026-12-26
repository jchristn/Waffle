namespace Waffle.Runner.Execution
{
    using System;
    using System.Threading;
    using Waffle.Hosting;
    using Waffle.Runner.Protocol;

    /// <summary>
    /// Place of one measurement, at the limiter and at the pause gate. Thread safe.
    /// </summary>
    internal sealed class RunnerPerformanceLease : IConcurrencyLease
    {
        private readonly IDisposable _Place;
        private readonly IDisposable _Lease;
        private int _Released = 0;

        /// <inheritdoc />
        public bool? Exclusive
        {
            get { return (_Lease as IConcurrencyLease)?.Exclusive; }
        }

        /// <summary>
        /// Create.
        /// </summary>
        /// <param name="place">Place at the pause gate. Not null.</param>
        /// <param name="lease">Lease of the limiter. Not null.</param>
        internal RunnerPerformanceLease(IDisposable place, IDisposable lease)
        {
            _Place = RunnerGuard.NotNull(place, nameof(place));
            _Lease = RunnerGuard.NotNull(lease, nameof(lease));
        }

        /// <inheritdoc />
        public void Dispose()
        {
            if (Interlocked.Exchange(ref _Released, 1) != 0) return;
            _Lease.Dispose();
            _Place.Dispose();
        }
    }
}
