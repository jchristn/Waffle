namespace Test.Shared.Performance
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Hosting;

    /// <summary>
    /// A limiter that records every lease. Thread safe.
    /// </summary>
    public sealed class RecordingLimiter : IConcurrencyLimiter
    {
        private readonly object _Lock = new object();
        private readonly List<ConcurrencyRequest> _Leases = new List<ConcurrencyRequest>();
        private int _Held = 0;

        /// <summary>
        /// Requests that got a lease (a copy).
        /// </summary>
        public List<ConcurrencyRequest> Leases
        {
            get { lock (_Lock) return new List<ConcurrencyRequest>(_Leases); }
        }

        /// <summary>
        /// Leases held now.
        /// </summary>
        public int Held
        {
            get { return Volatile.Read(ref _Held); }
        }

        /// <inheritdoc />
        public Task<IDisposable> AcquireAsync(ConcurrencyRequest request, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(request);
            token.ThrowIfCancellationRequested();
            lock (_Lock) _Leases.Add(request);
            Interlocked.Increment(ref _Held);
            return Task.FromResult<IDisposable>(new ConcurrencyLease(() => Interlocked.Decrement(ref _Held)));
        }
    }
}
