namespace Test.Consumer
{
    using System;
    using System.Threading;

    /// <summary>
    /// A place given by the host's limiter, returned once.
    /// </summary>
    internal sealed class HostPermit : IDisposable
    {
        private SemaphoreSlim? _Free;

        internal HostPermit(SemaphoreSlim free)
        {
            ArgumentNullException.ThrowIfNull(free);
            _Free = free;
        }

        public void Dispose()
        {
            Interlocked.Exchange(ref _Free, null)?.Release();
        }
    }
}
