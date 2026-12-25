namespace Test.Consumer
{
    using System;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Hosting;

    /// <summary>
    /// The host's own limiter: it counts its leases and says that it cannot keep other work away.
    /// </summary>
    internal sealed class CountingLimiter : IConcurrencyLimiter
    {
        private int _Leases = 0;

        internal int Leases
        {
            get { return Volatile.Read(ref _Leases); }
        }

        public Task<IDisposable> AcquireAsync(ConcurrencyRequest request, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(request);
            token.ThrowIfCancellationRequested();
            Interlocked.Increment(ref _Leases);
            return Task.FromResult<IDisposable>(new ConcurrencyLease(() => { }, false));
        }
    }
}
