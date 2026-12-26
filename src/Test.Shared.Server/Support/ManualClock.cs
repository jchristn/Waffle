namespace Test.Shared.Server.Support
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;

    /// <summary>
    /// A clock that a test moves. Its timers run when the test says so.
    /// </summary>
    public sealed class ManualClock : TimeProvider
    {
        private readonly List<Entry> _Timers = new List<Entry>();
        private DateTimeOffset _Now;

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
            return _Now;
        }

        /// <inheritdoc />
        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            ArgumentNullException.ThrowIfNull(callback);
            Entry ret = new Entry(this, () => callback(state));
            ret.Change(dueTime, period);
            _Timers.Add(ret);
            return ret;
        }

        /// <summary>
        /// Move the time and run every timer that is due.
        /// </summary>
        /// <param name="span">Time. Not negative.</param>
        public void Advance(TimeSpan span)
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(span, TimeSpan.Zero);
            DateTimeOffset end = _Now + span;
            while (true)
            {
                Entry? next = _Timers.Where(t => t.Due != null && t.Due <= end).OrderBy(t => t.Due).FirstOrDefault();
                if (next == null) break;
                _Now = next.Due!.Value;
                next.Run();
            }
            _Now = end;
        }

        private sealed class Entry : ITimer
        {
            private readonly ManualClock _Clock;
            private readonly Action _Work;

            internal DateTimeOffset? Due { get; private set; } = null;

            internal Entry(ManualClock clock, Action work)
            {
                _Clock = clock;
                _Work = work;
            }

            public bool Change(TimeSpan dueTime, TimeSpan period)
            {
                Due = dueTime == Timeout.InfiniteTimeSpan ? null : _Clock._Now + dueTime;
                return true;
            }

            public void Dispose()
            {
                Due = null;
            }

            public ValueTask DisposeAsync()
            {
                Dispose();
                return ValueTask.CompletedTask;
            }

            internal void Run()
            {
                Due = null;
                _Work();
            }
        }
    }
}
