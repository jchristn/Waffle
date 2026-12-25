namespace Waffle.Hosting
{
    using System;
    using System.Threading;

    /// <summary>
    /// A lease that runs an action once when it is disposed.
    /// </summary>
    public sealed class ConcurrencyLease : IConcurrencyLease
    {
        private Action? _Release;

        /// <inheritdoc />
        public bool? Exclusive { get; }

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="release">What to do on the first Dispose. Not null.</param>
        /// <param name="exclusive">Whether the host is free of other work: true, false, or null when that is not known.</param>
        public ConcurrencyLease(Action release, bool? exclusive = null)
        {
            ArgumentNullException.ThrowIfNull(release);
            _Release = release;
            Exclusive = exclusive;
        }

        /// <inheritdoc />
        public void Dispose()
        {
            Interlocked.Exchange(ref _Release, null)?.Invoke();
        }
    }
}
