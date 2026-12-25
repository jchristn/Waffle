namespace Waffle.Runner.Execution
{
    using System;
    using Waffle.Runner.Protocol;

    /// <summary>
    /// A process that a run started.
    /// </summary>
    public class RunnerProcessEntry
    {
        private int _Id = 1;
        private string _Name = "";
        private DateTime _StartedUtc = DateTime.UnixEpoch;

        /// <summary>
        /// Process id.
        /// Minimum 1. Default 1.
        /// </summary>
        public int Id
        {
            get { return _Id; }
            set { _Id = RunnerGuard.Range(value, 1, Int32.MaxValue); }
        }

        /// <summary>
        /// Process name.
        /// Not null.
        /// </summary>
        public string Name
        {
            get { return _Name; }
            set { _Name = RunnerGuard.NotNull(value); }
        }

        /// <summary>
        /// When it started, in UTC.
        /// </summary>
        public DateTime StartedUtc
        {
            get { return _StartedUtc; }
            set { _StartedUtc = RunnerGuard.Utc(value); }
        }
    }
}
