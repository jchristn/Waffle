namespace Waffle.Server.Core.Responses
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// Result of a connection test.
    /// </summary>
    public class SubjectTestResponse
    {
        private string _Message = "";
        private double _DurationMs = 0;
        private double? _FirstOutputMs = null;
        private double? _OutputTokensPerSecond = null;
        private long? _InputTokens = null;
        private long? _OutputTokens = null;
        private long? _ReasoningTokens = null;
        private List<string> _Warnings = new List<string>();

        /// <summary>
        /// Whether the subject answered.
        /// </summary>
        public bool Succeeded { get; set; } = false;

        /// <summary>
        /// What happened.
        /// </summary>
        public string Message
        {
            get { return _Message; }
            set { _Message = value ?? ""; }
        }

        /// <summary>
        /// Stable code when it failed: <c>endpointBlocked</c>, <c>endpointUnreachable</c>, <c>endpointRejected</c>, <c>subjectInvalid</c>, <c>runnerRequired</c>, <c>emptyReply</c>, or a code of the runner protocol when a runner tested it.
        /// </summary>
        public string? ErrorCode { get; set; }

        /// <summary>
        /// Model that answered.
        /// </summary>
        public string? ServedModel { get; set; }

        /// <summary>
        /// First 1,000 characters of the reply, in which the subject introduces itself.
        /// </summary>
        public string? Reply { get; set; }

        /// <summary>
        /// Time to the complete reply in milliseconds, or to the failure.
        /// </summary>
        public double DurationMs
        {
            get { return _DurationMs; }
            set { _DurationMs = Require.AtLeastZero(value); }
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

        /// <summary>
        /// What the test found out about tool calls: a value of <c>toolCalling</c>, or null when it is not known.
        /// </summary>
        public string? ToolCalling { get; set; }

        /// <summary>
        /// Warnings, such as an address that points to the server itself.
        /// </summary>
        public List<string> Warnings
        {
            get { return _Warnings; }
            set { _Warnings = Require.NoNulls(value); }
        }
    }
}
