namespace Waffle.Telemetry
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// Totals of a trace.
    /// </summary>
    public class TraceSummary
    {
        private string _RunId = "";
        private long _Records = 0;
        private long _DroppedRecords = 0;
        private long _DroppedContent = 0;
        private long _DamagedLines = 0;
        private long _UnknownRecords = 0;
        private SortedDictionary<string, long> _Kinds = new SortedDictionary<string, long>();
        private SortedDictionary<string, long> _Trials = new SortedDictionary<string, long>();
        private SortedDictionary<string, long> _Checks = new SortedDictionary<string, long>();
        private SortedDictionary<string, long> _Requests = new SortedDictionary<string, long>();
        private SortedDictionary<string, long> _Errors = new SortedDictionary<string, long>();
        private SortedDictionary<string, long> _Events = new SortedDictionary<string, long>();
        private long _Attempts = 0;
        private long _Retries = 0;
        private long _ToolCalls = 0;
        private long _InputTokens = 0;
        private long _OutputTokens = 0;
        private double _CostUsd = 0;
        private SortedDictionary<string, double> _StageMs = new SortedDictionary<string, double>();
        private SortedDictionary<string, TraceStatistic> _Timings = new SortedDictionary<string, TraceStatistic>();
        private List<TraceDimensionSummary> _Dimensions = new List<TraceDimensionSummary>();
        private TelemetryStatusEnum? _Status = null;

        /// <summary>
        /// Run id. Default empty. Null becomes empty.
        /// </summary>
        public string RunId
        {
            get { return _RunId; }
            set { _RunId = value ?? ""; }
        }

        /// <summary>
        /// How the run ended. Null when the trace has no run record.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">Not a known value.</exception>
        public TelemetryStatusEnum? Status
        {
            get { return _Status; }
            set { _Status = value == null ? null : Guard.Defined(value.Value); }
        }

        /// <summary>
        /// Model that was evaluated, or null.
        /// </summary>
        public string? Model { get; set; }

        /// <summary>
        /// Overall score, or null. Any value is valid.
        /// </summary>
        public double? Score { get; set; }

        /// <summary>
        /// Duration of the run in milliseconds, or null. Any value is valid.
        /// </summary>
        public double? DurationMs { get; set; }

        /// <summary>
        /// Whether the recorder delivered everything. Null when the trace does not say.
        /// </summary>
        public bool? TelemetryComplete { get; set; }

        /// <summary>
        /// Records, each piece of work counted once. Default 0, minimum 0; lower values become 0.
        /// </summary>
        public long Records
        {
            get { return _Records; }
            set { _Records = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Records the recorder lost. Default 0, minimum 0; lower values become 0.
        /// </summary>
        public long DroppedRecords
        {
            get { return _DroppedRecords; }
            set { _DroppedRecords = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Records that lost their content. Default 0, minimum 0; lower values become 0.
        /// </summary>
        public long DroppedContent
        {
            get { return _DroppedContent; }
            set { _DroppedContent = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Lines that could not be read. Default 0, minimum 0; lower values become 0.
        /// </summary>
        public long DamagedLines
        {
            get { return _DamagedLines; }
            set { _DamagedLines = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Records of kinds this version does not know. Default 0, minimum 0; lower values become 0.
        /// </summary>
        public long UnknownRecords
        {
            get { return _UnknownRecords; }
            set { _UnknownRecords = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Whether the file was cut short. Default false.
        /// </summary>
        public bool Truncated { get; set; }

        /// <summary>
        /// Records by kind. Default empty. Null becomes empty.
        /// </summary>
        public SortedDictionary<string, long> Kinds
        {
            get { return _Kinds; }
            set { _Kinds = value ?? new SortedDictionary<string, long>(); }
        }

        /// <summary>
        /// Trials by status. Default empty. Null becomes empty.
        /// </summary>
        public SortedDictionary<string, long> Trials
        {
            get { return _Trials; }
            set { _Trials = value ?? new SortedDictionary<string, long>(); }
        }

        /// <summary>
        /// Checks by status. Default empty. Null becomes empty.
        /// </summary>
        public SortedDictionary<string, long> Checks
        {
            get { return _Checks; }
            set { _Checks = value ?? new SortedDictionary<string, long>(); }
        }

        /// <summary>
        /// Requests by purpose. Default empty. Null becomes empty.
        /// </summary>
        public SortedDictionary<string, long> Requests
        {
            get { return _Requests; }
            set { _Requests = value ?? new SortedDictionary<string, long>(); }
        }

        /// <summary>
        /// Failed attempts by error class. Default empty. Null becomes empty.
        /// </summary>
        public SortedDictionary<string, long> Errors
        {
            get { return _Errors; }
            set { _Errors = value ?? new SortedDictionary<string, long>(); }
        }

        /// <summary>
        /// Events by type. Default empty. Null becomes empty.
        /// </summary>
        public SortedDictionary<string, long> Events
        {
            get { return _Events; }
            set { _Events = value ?? new SortedDictionary<string, long>(); }
        }

        /// <summary>
        /// Attempts. Default 0, minimum 0; lower values become 0.
        /// </summary>
        public long Attempts
        {
            get { return _Attempts; }
            set { _Attempts = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Attempts that were repeated. Default 0, minimum 0; lower values become 0.
        /// </summary>
        public long Retries
        {
            get { return _Retries; }
            set { _Retries = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Tool calls. Default 0, minimum 0; lower values become 0.
        /// </summary>
        public long ToolCalls
        {
            get { return _ToolCalls; }
            set { _ToolCalls = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Input tokens, judge included. Default 0, minimum 0; lower values become 0.
        /// </summary>
        public long InputTokens
        {
            get { return _InputTokens; }
            set { _InputTokens = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Output tokens, judge included. Default 0, minimum 0; lower values become 0.
        /// </summary>
        public long OutputTokens
        {
            get { return _OutputTokens; }
            set { _OutputTokens = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Cost in USD at the recorded prices, judge included. Default 0, minimum 0; lower values and values that are not a number become 0.
        /// </summary>
        public double CostUsd
        {
            get { return _CostUsd; }
            set { _CostUsd = Double.IsFinite(value) && value > 0 ? value : 0; }
        }

        /// <summary>
        /// Trial time by stage in milliseconds, all trials together. Default empty. Null becomes empty.
        /// </summary>
        public SortedDictionary<string, double> StageMs
        {
            get { return _StageMs; }
            set { _StageMs = value ?? new SortedDictionary<string, double>(); }
        }

        /// <summary>
        /// Spread of timings and rates, by field name. Default empty. Null becomes empty.
        /// </summary>
        public SortedDictionary<string, TraceStatistic> Timings
        {
            get { return _Timings; }
            set { _Timings = value ?? new SortedDictionary<string, TraceStatistic>(); }
        }

        /// <summary>
        /// Dimensions in order of name. Default empty. Null becomes empty.
        /// </summary>
        public List<TraceDimensionSummary> Dimensions
        {
            get { return _Dimensions; }
            set { _Dimensions = value ?? new List<TraceDimensionSummary>(); }
        }
    }
}
