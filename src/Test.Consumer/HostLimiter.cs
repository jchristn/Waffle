namespace Test.Consumer
{
    using System;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Hosting;

    /// <summary>
    /// The host's own limit: one request at a time, counted.
    /// </summary>
    internal sealed class HostLimiter : IConcurrencyLimiter, IDisposable
    {
        private readonly SemaphoreSlim _Free = new SemaphoreSlim(1, 1);
        private int _Given = 0;

        internal int Given
        {
            get { return Volatile.Read(ref _Given); }
        }

        internal bool AllReturned
        {
            get { return _Free.CurrentCount == 1; }
        }

        public async Task<IDisposable> AcquireAsync(ConcurrencyRequest request, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(request);
            await _Free.WaitAsync(token).ConfigureAwait(false);
            Interlocked.Increment(ref _Given);
            return new HostPermit(_Free);
        }

        public void Dispose()
        {
            _Free.Dispose();
        }
    }
}
