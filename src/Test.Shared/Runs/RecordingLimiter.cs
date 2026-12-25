namespace Test.Shared.Runs
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Hosting;

    /// <summary>
    /// A shared limiter with a fixed number of places that records what was asked and how many places were taken.
    /// </summary>
    public sealed class RecordingLimiter : IConcurrencyLimiter, IDisposable
    {
        private readonly SemaphoreSlim _Places;
        private readonly object _Lock = new object();
        private int _Held = 0;

        /// <summary>
        /// Places asked for, in order.
        /// </summary>
        public List<ConcurrencyRequest> Asked { get; } = new List<ConcurrencyRequest>();

        /// <summary>
        /// Places taken now.
        /// </summary>
        public int Held
        {
            get { return Volatile.Read(ref _Held); }
        }

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="places">Places, at least 1.</param>
        public RecordingLimiter(int places)
        {
            _Places = new SemaphoreSlim(places, places);
        }

        /// <inheritdoc />
        public async Task<IDisposable> AcquireAsync(ConcurrencyRequest request, CancellationToken token)
        {
            lock (_Lock) Asked.Add(request);
            await _Places.WaitAsync(token).ConfigureAwait(false);
            Interlocked.Increment(ref _Held);
            return new Place(this);
        }

        /// <inheritdoc />
        public void Dispose()
        {
            _Places.Dispose();
        }

        private void Release()
        {
            Interlocked.Decrement(ref _Held);
            _Places.Release();
        }

        private sealed class Place : IDisposable
        {
            private RecordingLimiter? _Owner;

            internal Place(RecordingLimiter owner)
            {
                _Owner = owner;
            }

            public void Dispose()
            {
                Interlocked.Exchange(ref _Owner, null)?.Release();
            }
        }
    }
}
