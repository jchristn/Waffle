namespace Waffle.Server.Core.Settings
{
    using System;
    using System.Threading;
    using System.Threading.Tasks;

    /// <summary>
    /// Waits whose length is a setting. A change of the settings also changes the waits that have begun. Thread safe.
    /// </summary>
    public sealed class LiveDelay
    {
        private readonly TimeProvider _Clock;
        private volatile TaskCompletionSource _Change = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="clock">Clock, or null for the one of the system.</param>
        public LiveDelay(TimeProvider? clock = null)
        {
            _Clock = clock ?? TimeProvider.System;
        }

        /// <summary>
        /// Tell every wait that settings changed.
        /// </summary>
        public void Changed()
        {
            Interlocked.Exchange(ref _Change, new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously)).TrySetResult();
        }

        /// <summary>
        /// Wait. The time that passed before a change counts.
        /// </summary>
        /// <param name="length">Reads the length from the settings. It is read again after each change. A negative length counts as 0.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public async Task WaitAsync(Func<TimeSpan> length, CancellationToken token = default)
        {
            Require.NotNull(length, nameof(length));
            long start = _Clock.GetTimestamp();
            while (true)
            {
                token.ThrowIfCancellationRequested();
                // Taken before the length is read, so that no change is missed.
                Task change = _Change.Task;
                TimeSpan left = length() - _Clock.GetElapsedTime(start);
                if (left <= TimeSpan.Zero) return;
                using CancellationTokenSource timer = CancellationTokenSource.CreateLinkedTokenSource(token);
                await Task.WhenAny(Task.Delay(left, _Clock, timer.Token), change).ConfigureAwait(false);
                await timer.CancelAsync().ConfigureAwait(false);
            }
        }
    }
}
