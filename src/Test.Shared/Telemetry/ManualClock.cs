namespace Test.Shared.Telemetry
{
    using System;
    using System.Threading;

    /// <summary>
    /// A clock that moves only when told to.
    /// </summary>
    public sealed class ManualClock : TimeProvider
    {
        private long _Milliseconds = 0;

        /// <summary>
        /// Time at the start.
        /// </summary>
        public DateTimeOffset Start { get; } = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

        /// <inheritdoc />
        public override long TimestampFrequency
        {
            get { return 1000; }
        }

        /// <summary>
        /// Move the clock.
        /// </summary>
        /// <param name="milliseconds">Milliseconds, at least 0.</param>
        public void Advance(int milliseconds)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(milliseconds);
            Interlocked.Add(ref _Milliseconds, milliseconds);
        }

        /// <inheritdoc />
        public override long GetTimestamp()
        {
            return Interlocked.Read(ref _Milliseconds);
        }

        /// <inheritdoc />
        public override DateTimeOffset GetUtcNow()
        {
            return Start.AddMilliseconds(GetTimestamp());
        }
    }
}
