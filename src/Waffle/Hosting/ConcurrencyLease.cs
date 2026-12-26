namespace Waffle.Hosting
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;

    /// <summary>
    /// A lease that runs an action once when it is disposed.
    /// </summary>
    public sealed class ConcurrencyLease : ISharedLease
    {
        private Action? _Release;
        private readonly IReadOnlyList<string> _WaitedFor = Array.Empty<string>();

        /// <inheritdoc />
        public bool? Exclusive { get; }

        /// <inheritdoc />
        /// <exception cref="ArgumentNullException">The value or one of its items is null.</exception>
        public IReadOnlyList<string> WaitedFor
        {
            get { return _WaitedFor; }
            init { _WaitedFor = Guard.NoNulls(value, nameof(WaitedFor)).ToList(); }
        }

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
