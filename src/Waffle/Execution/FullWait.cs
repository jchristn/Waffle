namespace Waffle.Execution
{
    using System;
    using System.Threading;
    using System.Threading.Tasks;

    /// <summary>
    /// Waits that are never shorter than asked. The timers of Windows count in ticks of about 16 ms, so one delay can end
    /// that much early, and a provider that named a time would refuse the request again.
    /// </summary>
    internal static class FullWait
    {
        // Each round leaves less than a tick. The limit ends the loop when the clock of a caller does not move with the timers.
        private const int _MaxRounds = 5;

        /// <summary>
        /// Wait.
        /// </summary>
        /// <param name="delay">Time to wait. Zero and less return at once.</param>
        /// <param name="clock">Clock. Not null.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        /// <exception cref="OperationCanceledException">The wait was canceled.</exception>
        internal static async Task RunAsync(TimeSpan delay, TimeProvider clock, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(clock);
            long start = clock.GetTimestamp();
            TimeSpan left = delay;
            for (int i = 0; i < _MaxRounds && left > TimeSpan.Zero; i++)
            {
                // A delay is cut to whole milliseconds, so a rest below one would not wait at all.
                await Task.Delay(TimeSpan.FromMilliseconds(Math.Ceiling(left.TotalMilliseconds)), clock, token).ConfigureAwait(false);
                left = delay - clock.GetElapsedTime(start);
            }
        }
    }
}
