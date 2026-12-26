namespace Test.Shared.Server.Support
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;

    /// <summary>
    /// A clock that a test moves. Its timers run when the test says so. Thread safe.
    /// </summary>
    public sealed class ManualClock : TimeProvider
    {
        private readonly List<Entry> _Timers = new List<Entry>();
        private readonly object _Lock = new object();
        private DateTimeOffset _Now;

        /// <inheritdoc />
        public override long TimestampFrequency
        {
            get { return TimeSpan.TicksPerSecond; }
        }

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="now">Time in UTC. Any value is valid.</param>
        public ManualClock(DateTime now)
        {
            _Now = new DateTimeOffset(DateTime.SpecifyKind(now, DateTimeKind.Utc));
        }

        /// <inheritdoc />
        public override DateTimeOffset GetUtcNow()
        {
            lock (_Lock) return _Now;
        }

        /// <inheritdoc />
        public override long GetTimestamp()
        {
            return GetUtcNow().UtcTicks;
        }

        /// <inheritdoc />
        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            ArgumentNullException.ThrowIfNull(callback);
            Entry ret = new Entry(this, () => callback(state));
            ret.Change(dueTime, period);
            lock (_Lock) _Timers.Add(ret);
            return ret;
        }

        /// <summary>
        /// Move the time and run every timer that is due.
        /// </summary>
        /// <param name="span">Time. Not negative.</param>
        public void Advance(TimeSpan span)
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(span, TimeSpan.Zero);
            DateTimeOffset end = GetUtcNow() + span;
            while (true)
            {
                Entry? next;
                lock (_Lock)
                {
                    next = _Timers.Where(t => t.Due != null && t.Due <= end).OrderBy(t => t.Due).FirstOrDefault();
                    _Now = next?.Due ?? end;
                    if (next == null) return;
                    next.Due = null;
                }
                next.Run();
            }
        }

        private sealed class Entry : ITimer
        {
            private readonly ManualClock _Clock;
            private readonly Action _Work;

            internal DateTimeOffset? Due { get; set; } = null;

            internal Entry(ManualClock clock, Action work)
            {
                _Clock = clock;
                _Work = work;
            }

            public bool Change(TimeSpan dueTime, TimeSpan period)
            {
                lock (_Clock._Lock) Due = dueTime == Timeout.InfiniteTimeSpan ? null : _Clock._Now + dueTime;
                return true;
            }

            public void Dispose()
            {
                lock (_Clock._Lock) Due = null;
            }

            public ValueTask DisposeAsync()
            {
                Dispose();
                return ValueTask.CompletedTask;
            }

            internal void Run()
            {
                _Work();
            }
        }
    }
}
