namespace Waffle.Runner.Execution
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Hosting;
    using Waffle.Runner.Protocol;

    /// <summary>
    /// A lease for a whole run that can be paused: each trial waits for the pause gate before its first request. Thread safe.
    /// </summary>
    internal sealed class RunnerRunLease : IRunLease, ISharedLease
    {
        private readonly RunnerPauseGate _Gate;
        private readonly IDisposable _Inner;
        private Action? _Released;

        /// <inheritdoc />
        public bool? Exclusive
        {
            get { return (_Inner as IConcurrencyLease)?.Exclusive; }
        }

        /// <inheritdoc />
        public IReadOnlyList<string> WaitedFor
        {
            get { return (_Inner as ISharedLease)?.WaitedFor ?? Array.Empty<string>(); }
        }

        internal RunnerRunLease(RunnerPauseGate gate, IDisposable inner, Action released)
        {
            _Gate = RunnerGuard.NotNull(gate, nameof(gate));
            _Inner = RunnerGuard.NotNull(inner, nameof(inner));
            _Released = RunnerGuard.NotNull(released, nameof(released));
        }

        /// <inheritdoc />
        public async Task EnterAsync(ConcurrencyRequest request, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(request);
            await _Gate.EnterAsync(token).ConfigureAwait(false);
            // The limiter of the host may have a gate of its own.
            if (_Inner is IRunLease inner) await inner.EnterAsync(request, token).ConfigureAwait(false);
        }

        /// <inheritdoc />
        public void Dispose()
        {
            Action? released = Interlocked.Exchange(ref _Released, null);
            if (released == null) return;
            released();
            _Inner.Dispose();
        }
    }
}
