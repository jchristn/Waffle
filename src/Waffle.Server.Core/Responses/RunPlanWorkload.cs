namespace Waffle.Server.Core.Responses
{
    /// <summary>
    /// One set of timed requests a run would send.
    /// </summary>
    public class RunPlanWorkload
    {
        private string _Probe = "";
        private string _Name = "";
        private int _Concurrency = 0;
        private int _TargetInputTokens = 0;
        private int _OutputTokens = 0;
        private long _Requests = 0;

        /// <summary>
        /// Probe. Null becomes empty.
        /// </summary>
        public string Probe
        {
            get { return _Probe; }
            set { _Probe = value ?? ""; }
        }

        /// <summary>
        /// Name of the workload. Null becomes empty.
        /// </summary>
        public string Name
        {
            get { return _Name; }
            set { _Name = value ?? ""; }
        }

        /// <summary>
        /// Requests at the same time. Minimum 0.
        /// </summary>
        public int Concurrency
        {
            get { return _Concurrency; }
            set { _Concurrency = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Input size asked for. Minimum 0.
        /// </summary>
        public int TargetInputTokens
        {
            get { return _TargetInputTokens; }
            set { _TargetInputTokens = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Most output tokens of a request. Minimum 0.
        /// </summary>
        public int OutputTokens
        {
            get { return _OutputTokens; }
            set { _OutputTokens = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Requests, warm-up included and before retries. 0 when it is skipped. Minimum 0.
        /// </summary>
        public long Requests
        {
            get { return _Requests; }
            set { _Requests = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Why it will not run, in English, or null when it will.
        /// </summary>
        public string? SkipReason { get; set; }
    }
}
