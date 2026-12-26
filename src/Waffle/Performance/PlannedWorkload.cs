namespace Waffle.Performance
{
    using Waffle.Configuration;
    using Waffle.Reporting;

    /// <summary>
    /// One workload of a performance plan: requests of the same size, sent the same way.
    /// </summary>
    public class PlannedWorkload
    {
        private string _Probe = "";
        private string _Name = "";
        private int _InputTokens = 1;
        private int _OutputTokens = 1;
        private int _Concurrency = 1;
        private int _WarmupIterations = 0;
        private int _Repetitions = 1;
        private ResolvedSettings _Settings = new ResolvedSettings();

        /// <summary>
        /// Probe name.
        /// Not null; one of PerformanceProbes.All.
        /// </summary>
        public string Probe
        {
            get { return _Probe; }
            set { _Probe = PerformanceProbes.Checked(value, nameof(Probe)); }
        }

        /// <summary>
        /// Workload name, unique in the plan, for example "input-scaling/32000".
        /// Not empty.
        /// </summary>
        public string Name
        {
            get { return _Name; }
            set { _Name = Guard.NotBlank(value); }
        }

        /// <summary>
        /// Input tokens aimed for.
        /// Minimum 1, maximum 2000000.
        /// </summary>
        public int InputTokens
        {
            get { return _InputTokens; }
            set { _InputTokens = Guard.Setting(value, 1, 2000000); }
        }

        /// <summary>
        /// Output tokens asked for.
        /// Minimum 1, maximum 2000000.
        /// </summary>
        public int OutputTokens
        {
            get { return _OutputTokens; }
            set { _OutputTokens = Guard.Setting(value, 1, 2000000); }
        }

        /// <summary>
        /// Simultaneous clients. Each sends its next request when its previous one ends.
        /// Default 1, minimum 1, maximum 1024.
        /// </summary>
        public int Concurrency
        {
            get { return _Concurrency; }
            set { _Concurrency = Guard.Setting(value, 1, 1024); }
        }

        /// <summary>
        /// Warm-up iterations of each client.
        /// Default 0, minimum 0, maximum 100.
        /// </summary>
        public int WarmupIterations
        {
            get { return _WarmupIterations; }
            set { _WarmupIterations = Guard.Setting(value, 0, 100); }
        }

        /// <summary>
        /// Measured iterations of each client.
        /// Default 1, minimum 1, maximum 10000.
        /// </summary>
        public int Repetitions
        {
            get { return _Repetitions; }
            set { _Repetitions = Guard.Setting(value, 1, 10000); }
        }

        /// <summary>
        /// Whether the prompts share their beginning, so that a prompt cache can help.
        /// </summary>
        public bool SharedPrompt { get; set; } = false;

        /// <summary>
        /// Why the workload will not run, or null.
        /// </summary>
        public string? SkipReason { get; set; }

        /// <summary>
        /// Code and values of SkipReason, or null when it has none.
        /// </summary>
        public ReportMessage? SkipMessage { get; set; }

        internal void Skip(ReportMessage reason)
        {
            SkipMessage = Guard.NotNull(reason, nameof(reason));
            SkipReason = reason.Text;
        }

        /// <summary>
        /// Settings in effect for the probe.
        /// Not null.
        /// </summary>
        public ResolvedSettings Settings
        {
            get { return _Settings; }
            set { _Settings = Guard.NotNull(value); }
        }

        /// <summary>
        /// Requests without retries, warm-up included. 0 when skipped.
        /// </summary>
        public long Requests
        {
            get { return SkipReason != null ? 0 : (long)Concurrency * (WarmupIterations + Repetitions); }
        }
    }
}
