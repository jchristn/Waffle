namespace Test.Shared.Performance
{
    using System;
    using System.Threading;

    /// <summary>
    /// The clock of the system with timers that end up to 16 ms early, as those of Windows can.
    /// </summary>
    public sealed class EarlyClock : TimeProvider
    {
        /// <inheritdoc />
        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            ArgumentNullException.ThrowIfNull(callback);
            TimeSpan early = TimeSpan.FromMilliseconds(16);
            return base.CreateTimer(callback, state, dueTime > early ? dueTime - early : dueTime, period);
        }
    }
}
