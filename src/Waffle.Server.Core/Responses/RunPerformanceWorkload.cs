namespace Waffle.Server.Core.Responses
{
    using System.Collections.Generic;

    /// <summary>
    /// Outcome of one set of timed requests.
    /// </summary>
    public class RunPerformanceWorkload
    {
        private string _Probe = "";
        private string _Name = "";
        private int _Concurrency = 0;
        private int _TargetInputTokens = 0;
        private int _Requests = 0;
        private int _Succeeded = 0;
        private int _Failed = 0;
        private int _Retries = 0;
        private Dictionary<string, int> _Failures = new Dictionary<string, int>();
        private double? _RequestsPerSecond = null;
        private double? _OutputTokensPerSecond = null;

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
        /// Requests without warm-up, retries included. Minimum 0.
        /// </summary>
        public int Requests
        {
            get { return _Requests; }
            set { _Requests = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Requests that succeeded. Minimum 0.
        /// </summary>
        public int Succeeded
        {
            get { return _Succeeded; }
            set { _Succeeded = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Requests that failed. Minimum 0.
        /// </summary>
        public int Failed
        {
            get { return _Failed; }
            set { _Failed = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Requests that were sent again. Minimum 0.
        /// </summary>
        public int Retries
        {
            get { return _Retries; }
            set { _Retries = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Failed requests by kind of failure.
        /// </summary>
        public Dictionary<string, int> Failures
        {
            get { return _Failures; }
            set { _Failures = Require.NoNulls(value); }
        }

        /// <summary>
        /// Whether everything planned was measured.
        /// </summary>
        public bool Complete { get; set; } = false;

        /// <summary>
        /// Why it was skipped, in English, or null.
        /// </summary>
        public string? SkipReason { get; set; }

        /// <summary>
        /// Why it is not complete, in English, or null.
        /// </summary>
        public string? IncompleteReason { get; set; }

        /// <summary>
        /// Successful requests per second, or null when it was not measured. Minimum 0.
        /// </summary>
        public double? RequestsPerSecond
        {
            get { return _RequestsPerSecond; }
            set { _RequestsPerSecond = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Output tokens per second of all clients together, or null when it was not measured. Minimum 0.
        /// </summary>
        public double? OutputTokensPerSecond
        {
            get { return _OutputTokensPerSecond; }
            set { _OutputTokensPerSecond = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Whether output tokens were estimated.
        /// </summary>
        public bool TokensEstimated { get; set; } = false;
    }
}
