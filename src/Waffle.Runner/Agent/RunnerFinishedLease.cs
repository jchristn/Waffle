namespace Waffle.Runner.Agent
{
    using System;
    using Waffle.Runner.Protocol;

    /// <summary>
    /// A lease that ended and was delivered or given up. Remembered so that a late copy of its offer is not run again.
    /// </summary>
    public class RunnerFinishedLease
    {
        private string _RunId = "";
        private long _LeaseEpoch = 1;

        /// <summary>
        /// The run.
        /// 1 to 64 letters, digits, _ or -.
        /// </summary>
        public string RunId
        {
            get { return _RunId; }
            set { _RunId = RunnerGuard.Id(value); }
        }

        /// <summary>
        /// Highest epoch that ended.
        /// Default 1, minimum 1.
        /// </summary>
        public long LeaseEpoch
        {
            get { return _LeaseEpoch; }
            set { _LeaseEpoch = RunnerGuard.Range(value, 1, Int64.MaxValue); }
        }
    }
}
