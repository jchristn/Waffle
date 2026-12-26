namespace Waffle.Performance
{
    using System;
    using System.Collections.Generic;
    using Waffle.Reporting;

    /// <summary>
    /// Result of a performance measurement. It never affects a behavior score.
    /// </summary>
    public class PerformanceResult
    {
        private string _SchemaVersion = "1.0";
        private double _DurationMs = 0;
        private List<string> _IncompleteReasons = new List<string>();
        private string _Model = "";
        private int _Seed = 0;
        private List<PerformanceSettingValue> _Settings = new List<PerformanceSettingValue>();
        private List<PerformanceWorkload> _Workloads = new List<PerformanceWorkload>();
        private TimeoutSuggestion _Timeouts = new TimeoutSuggestion();
        private PerformanceUsage _Usage = new PerformanceUsage();
        private List<string> _Warnings = new List<string>();
        private List<ReportMessage>? _Messages = null;
        private List<PerformanceSample> _Samples = new List<PerformanceSample>();

        /// <summary>
        /// Schema version.
        /// Default 1.0. Not empty.
        /// </summary>
        public string SchemaVersion
        {
            get { return _SchemaVersion; }
            set { _SchemaVersion = Guard.NotBlank(value); }
        }

        /// <summary>
        /// Run id given on the request, or null.
        /// </summary>
        public string? RunId { get; set; }

        /// <summary>
        /// When the measurement started, in UTC.
        /// </summary>
        public DateTime StartedUtc { get; set; } = DateTime.UnixEpoch;

        /// <summary>
        /// How long the measurement took. Minimum 0; a lower number becomes 0.
        /// </summary>
        public double DurationMs
        {
            get { return _DurationMs; }
            set { _DurationMs = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Whether everything planned was measured. An incomplete result must not be presented as a full one.
        /// </summary>
        public bool Complete { get; set; } = false;

        /// <summary>
        /// Why the result is incomplete. Empty when complete.
        /// Not null, contains no null.
        /// </summary>
        public List<string> IncompleteReasons
        {
            get { return _IncompleteReasons; }
            set { _IncompleteReasons = Guard.NoNulls(value); }
        }

        /// <summary>
        /// Requested model.
        /// Not null.
        /// </summary>
        public string Model
        {
            get { return _Model; }
            set { _Model = Guard.NotNull(value); }
        }

        /// <summary>
        /// Model the endpoint said it served, or null.
        /// </summary>
        public string? ServedModel { get; set; }

        /// <summary>
        /// API provider, or null.
        /// </summary>
        public string? Provider { get; set; }

        /// <summary>
        /// Base URL without user info, or null.
        /// </summary>
        public string? Endpoint { get; set; }

        /// <summary>
        /// Seed of the prompts. Minimum 0; a lower number becomes 0.
        /// </summary>
        public int Seed
        {
            get { return _Seed; }
            set { _Seed = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Settings in effect, by probe.
        /// Not null, contains no null.
        /// </summary>
        public List<PerformanceSettingValue> Settings
        {
            get { return _Settings; }
            set { _Settings = Guard.NoNulls(value); }
        }

        /// <summary>
        /// Workloads in the order they ran.
        /// Not null, contains no null.
        /// </summary>
        public List<PerformanceWorkload> Workloads
        {
            get { return _Workloads; }
            set { _Workloads = Guard.NoNulls(value); }
        }

        /// <summary>
        /// Result of the context-window probe, or null when it was not selected.
        /// </summary>
        public ContextWindowResult? ContextWindow { get; set; }

        /// <summary>
        /// Result of the cached probe, or null when it was not selected.
        /// </summary>
        public CacheBenefit? Cache { get; set; }

        /// <summary>
        /// Suggested timeouts and their inputs.
        /// Not null.
        /// </summary>
        public TimeoutSuggestion Timeouts
        {
            get { return _Timeouts; }
            set { _Timeouts = Guard.NotNull(value); }
        }

        /// <summary>
        /// Requests, tokens and cost.
        /// Not null.
        /// </summary>
        public PerformanceUsage Usage
        {
            get { return _Usage; }
            set { _Usage = Guard.NotNull(value); }
        }

        /// <summary>
        /// Things to know when reading the numbers.
        /// Not null, contains no null.
        /// </summary>
        public List<string> Warnings
        {
            get { return _Warnings; }
            set { _Warnings = Guard.NoNulls(value); }
        }

        /// <summary>
        /// Codes and values of the sentences that say why something was not measured: in IncompleteReasons, in the warnings about
        /// skipped workloads, timeouts and context, in SkipReason and IncompleteReason of a workload and in the reasons of the
        /// timeouts and of the context window. Each has the sentence as its text. Null when there are none.
        /// Contains no null.
        /// </summary>
        public List<ReportMessage>? Messages
        {
            get { return _Messages; }
            set { _Messages = value == null ? null : Guard.NoNulls(value); }
        }

        /// <summary>
        /// Every attempt, warm-up and failures included, by workload, iteration and client.
        /// Not null, contains no null.
        /// </summary>
        public List<PerformanceSample> Samples
        {
            get { return _Samples; }
            set { _Samples = Guard.NoNulls(value); }
        }
    }
}
