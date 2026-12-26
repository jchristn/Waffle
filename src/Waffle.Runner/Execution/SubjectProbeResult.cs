namespace Waffle.Runner.Execution
{
    using System;

    /// <summary>
    /// What a connection test measured. Negative numbers become 0, and numbers that are not finite become null.
    /// </summary>
    public class SubjectProbeResult
    {
        private double _DurationMs = 0;
        private double? _FirstOutputMs = null;
        private double? _OutputTokensPerSecond = null;
        private long? _InputTokens = null;
        private long? _OutputTokens = null;
        private long? _ReasoningTokens = null;

        /// <summary>
        /// What is wrong with the reply, or null when the subject answered.
        /// </summary>
        public string? Problem { get; set; }

        /// <summary>
        /// Model that answered.
        /// </summary>
        public string? ServedModel { get; set; }

        /// <summary>
        /// The reply, without white space around it.
        /// </summary>
        public string? Reply { get; set; }

        /// <summary>
        /// A value of <see cref="ToolCallings"/>, or null when it is not known.
        /// </summary>
        public string? ToolCalling { get; set; }

        /// <summary>
        /// Time to the complete reply in milliseconds.
        /// </summary>
        public double DurationMs
        {
            get { return _DurationMs; }
            set { _DurationMs = Double.IsFinite(value) ? Math.Max(0, value) : 0; }
        }

        /// <summary>
        /// Time to the first output in milliseconds, or null when the reply was not streamed.
        /// </summary>
        public double? FirstOutputMs
        {
            get { return _FirstOutputMs; }
            set { _FirstOutputMs = value == null || !Double.IsFinite(value.Value) ? null : Math.Max(0, value.Value); }
        }

        /// <summary>
        /// Output tokens per second after the first output, or null when it could not be measured.
        /// </summary>
        public double? OutputTokensPerSecond
        {
            get { return _OutputTokensPerSecond; }
            set { _OutputTokensPerSecond = value == null || !Double.IsFinite(value.Value) ? null : Math.Max(0, value.Value); }
        }

        /// <summary>
        /// Input tokens the endpoint reported, or null.
        /// </summary>
        public long? InputTokens
        {
            get { return _InputTokens; }
            set { _InputTokens = value == null ? null : Math.Max(0, value.Value); }
        }

        /// <summary>
        /// Output tokens the endpoint reported, with those for reasoning, or null.
        /// </summary>
        public long? OutputTokens
        {
            get { return _OutputTokens; }
            set { _OutputTokens = value == null ? null : Math.Max(0, value.Value); }
        }

        /// <summary>
        /// Reasoning tokens the endpoint reported, or null.
        /// </summary>
        public long? ReasoningTokens
        {
            get { return _ReasoningTokens; }
            set { _ReasoningTokens = value == null ? null : Math.Max(0, value.Value); }
        }
    }
}
