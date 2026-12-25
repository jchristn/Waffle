namespace Waffle.Execution
{
    using System;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Hosting;

    /// <summary>
    /// Stands in for the host's limiter while a run holds one lease: requests take no place, and wait only when the lease
    /// holds them back. Thread safe.
    /// </summary>
    internal sealed class RunLeaseGate : IConcurrencyLimiter
    {
        private readonly IConcurrencyLimiter _Limiter;
        private volatile IDisposable? _Lease = null;

        internal RunLeaseGate(IConcurrencyLimiter limiter)
        {
            _Limiter = Guard.NotNull(limiter, nameof(limiter));
        }

        /// <summary>
        /// Take the lease of the run.
        /// </summary>
        internal async Task<IDisposable> OpenAsync(ConcurrencyRequest request, CancellationToken token)
        {
            Guard.NotNull(request, nameof(request)).Scope = LimiterScopeEnum.Run;
            IDisposable lease = await _Limiter.AcquireAsync(request, token).ConfigureAwait(false);
            _Lease = lease;
            return lease;
        }

        /// <inheritdoc />
        public async Task<IDisposable> AcquireAsync(ConcurrencyRequest request, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(request);
            token.ThrowIfCancellationRequested();
            IDisposable? lease = _Lease;
            if (lease is IRunLease run) await run.EnterAsync(request, token).ConfigureAwait(false);
            return new ConcurrencyLease(() => { }, (lease as IConcurrencyLease)?.Exclusive);
        }
    }
}
