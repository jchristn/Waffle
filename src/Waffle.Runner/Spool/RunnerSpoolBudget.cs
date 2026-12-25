namespace Waffle.Runner.Spool
{
    using System;
    using System.Threading;
    using Waffle.Runner.Protocol;

    /// <summary>
    /// Counts the bytes of all spools of a runner against one limit. Thread safe.
    /// </summary>
    public class RunnerSpoolBudget
    {
        private long _MaxBytes;
        private long _Bytes = 0;
        private long _Queued = 0;

        /// <summary>
        /// Limit in bytes. Minimum 1. The states and the end of a run, a few hundred bytes each, are written even above it.
        /// </summary>
        public long MaxBytes
        {
            get { return Interlocked.Read(ref _MaxBytes); }
            set { Interlocked.Exchange(ref _MaxBytes, RunnerGuard.Range(value, 1, Int64.MaxValue)); }
        }

        /// <summary>
        /// Bytes on disk.
        /// </summary>
        public long Bytes
        {
            get { return Math.Max(0, Interlocked.Read(ref _Bytes)); }
        }

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="maxBytes">Limit in bytes, at least 1.</param>
        /// <exception cref="ArgumentOutOfRangeException">The limit is below 1.</exception>
        public RunnerSpoolBudget(long maxBytes)
        {
            MaxBytes = RunnerGuard.Range(maxBytes, 1, Int64.MaxValue, nameof(maxBytes));
        }

        /// <summary>
        /// What may still be written: content up to 80 percent of the limit, records up to 90 percent, a report up to the limit.
        /// </summary>
        /// <param name="more">Bytes about to be written, 0 or more.</param>
        /// <returns>The room left after writing them.</returns>
        public RunnerSpoolRoomEnum RoomFor(long more)
        {
            double used = (double)Bytes + Math.Max(0, Interlocked.Read(ref _Queued)) + Math.Max(more, 0);
            double max = MaxBytes;
            if (used <= max * 0.8) return RunnerSpoolRoomEnum.Plenty;
            if (used <= max * 0.9) return RunnerSpoolRoomEnum.NoContent;
            return used <= max ? RunnerSpoolRoomEnum.NoRecords : RunnerSpoolRoomEnum.Full;
        }

        /// <summary>
        /// Count bytes that wait in memory to be written. They need room later, so they count toward the limit now.
        /// </summary>
        /// <param name="bytes">Bytes, negative once they were written or dropped. Any value is valid.</param>
        internal void Queue(long bytes)
        {
            Interlocked.Add(ref _Queued, bytes);
        }

        internal void Add(long bytes)
        {
            Interlocked.Add(ref _Bytes, bytes);
        }
    }
}
