namespace Waffle.Runner.Agent
{
    using System;
    using Waffle.Runner.Protocol;

    /// <summary>
    /// What a runner remembers about a run that ended before it was complete, beside its journals, in kept.json.
    /// </summary>
    public class RunnerKeptFile
    {
        private string _RunnerId = "";
        private string _RunId = "";
        private long _LeaseEpoch = 1;
        private int _Attempt = 1;
        private DateTime _KeptUtc = DateTime.UnixEpoch;

        /// <summary>
        /// Enrollment that made the trials.
        /// 1 to 64 letters, digits, _ or -.
        /// </summary>
        public string RunnerId
        {
            get { return _RunnerId; }
            set { _RunnerId = RunnerGuard.Id(value); }
        }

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
        /// Lease that ended.
        /// Default 1, minimum 1.
        /// </summary>
        public long LeaseEpoch
        {
            get { return _LeaseEpoch; }
            set { _LeaseEpoch = RunnerGuard.Range(value, 1, Int64.MaxValue); }
        }

        /// <summary>
        /// Attempts so far. The next one gets a higher number, because records of all of them belong together.
        /// Default 1, 1 to 1000000.
        /// </summary>
        public int Attempt
        {
            get { return _Attempt; }
            set { _Attempt = RunnerGuard.Range(value, 1, 1000000); }
        }

        /// <summary>
        /// Seed of the run. Any value is valid. Default 0.
        /// </summary>
        public int Seed { get; set; } = 0;

        /// <summary>
        /// When the lease ended, in UTC. The oldest runs are deleted first.
        /// </summary>
        public DateTime KeptUtc
        {
            get { return _KeptUtc; }
            set { _KeptUtc = RunnerGuard.Utc(value); }
        }
    }
}
