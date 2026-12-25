namespace Test.Shared.Packs
{
    using System.Diagnostics;
    using System.Threading;
    using Waffle.Subjects;

    /// <summary>
    /// Counts processes. Thread safe.
    /// </summary>
    public sealed class CountingObserver : IProcessObserver
    {
        private int _Started = 0;
        private int _Ended = 0;

        /// <summary>
        /// Processes started.
        /// </summary>
        public int StartedCount
        {
            get { return Volatile.Read(ref _Started); }
        }

        /// <summary>
        /// Processes ended.
        /// </summary>
        public int EndedCount
        {
            get { return Volatile.Read(ref _Ended); }
        }

        /// <inheritdoc />
        public void Started(Process process)
        {
            Interlocked.Increment(ref _Started);
        }

        /// <inheritdoc />
        public void Ended(int processId)
        {
            Interlocked.Increment(ref _Ended);
        }
    }
}
