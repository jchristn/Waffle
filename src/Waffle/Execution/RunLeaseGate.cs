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
        private volatile IRunLease? _Lease = null;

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
            _Lease = lease as IRunLease;
            return lease;
        }

        /// <inheritdoc />
        public async Task<IDisposable> AcquireAsync(ConcurrencyRequest request, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(request);
            token.ThrowIfCancellationRequested();
            IRunLease? lease = _Lease;
            if (lease != null) await lease.EnterAsync(request, token).ConfigureAwait(false);
            return new ConcurrencyLease(() => { }, lease?.Exclusive);
        }
    }
}
