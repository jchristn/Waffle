namespace Waffle.Execution
{
    using System;
    using System.Diagnostics;
    using System.Threading;

    /// <summary>
    /// The time limit of one trial. It stands still while the trial waits for a place, because that wait is not the
    /// subject's doing. Thread safe.
    /// </summary>
    internal sealed class TrialClock : IDisposable
    {
        private readonly object _Lock = new object();
        private readonly CancellationTokenSource _Cts = new CancellationTokenSource();
        private readonly bool _Limited;
        private TimeSpan _Left;
        private long _Since;
        private bool _Running = false;

        internal CancellationToken Token
        {
            get { return _Cts.Token; }
        }

        internal bool Expired
        {
            get { return _Cts.IsCancellationRequested; }
        }

        internal TrialClock(int? seconds)
        {
            Guard.Range(seconds, 1, 86400, nameof(seconds));
            _Limited = seconds != null;
            _Left = TimeSpan.FromSeconds(seconds ?? 0);
            Resume();
        }

        internal void Pause()
        {
            lock (_Lock)
            {
                if (!_Limited || !_Running) return;
                _Running = false;
                _Left -= Stopwatch.GetElapsedTime(_Since);
                _Cts.CancelAfter(_Left > TimeSpan.Zero ? Timeout.InfiniteTimeSpan : TimeSpan.Zero);
            }
        }

        internal void Resume()
        {
            lock (_Lock)
            {
                if (!_Limited || _Running) return;
                _Running = true;
                _Since = Stopwatch.GetTimestamp();
                _Cts.CancelAfter(_Left > TimeSpan.Zero ? _Left : TimeSpan.Zero);
            }
        }

        /// <inheritdoc />
        public void Dispose()
        {
            _Cts.Dispose();
        }
    }
}
