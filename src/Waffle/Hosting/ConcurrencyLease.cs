namespace Waffle.Hosting
{
    using System;
    using System.Threading;

    /// <summary>
    /// A lease that runs an action once when it is disposed.
    /// </summary>
    public sealed class ConcurrencyLease : IDisposable
    {
        private Action? _Release;

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="release">What to do on the first Dispose. Not null.</param>
        public ConcurrencyLease(Action release)
        {
            ArgumentNullException.ThrowIfNull(release);
            _Release = release;
        }

        /// <inheritdoc />
        public void Dispose()
        {
            Interlocked.Exchange(ref _Release, null)?.Invoke();
        }
    }
}
