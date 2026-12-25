namespace Waffle.Subjects
{
    using System.Collections.Generic;
    using Waffle.Cases;

    /// <summary>
    /// The subject's reply to one request.
    /// </summary>
    public class SubjectResponse
    {
        private string _Content = "";
        private List<ToolCall> _ToolCalls = new List<ToolCall>();
        private int _MalformedToolCalls = 0;

        /// <summary>
        /// Text content. Never null.
        /// Null becomes the default.
        /// </summary>
        public string Content
        {
            get { return _Content; }
            set { _Content = value ?? ""; }
        }

        /// <summary>
        /// Tool calls requested. Empty when none.
        /// Null becomes the default.
        /// </summary>
        public List<ToolCall> ToolCalls
        {
            get { return _ToolCalls; }
            set { _ToolCalls = value ?? new List<ToolCall>(); }
        }

        /// <summary>
        /// Token usage, when reported.
        /// </summary>
        public TokenUsage? Usage { get; set; }

        /// <summary>
        /// Model name reported by the endpoint.
        /// </summary>
        public string? ServedModel { get; set; }

        /// <summary>
        /// Finish or stop reason reported by the endpoint.
        /// </summary>
        public string? FinishReason { get; set; }

        /// <summary>
        /// Tool calls the subject could not parse (for example arguments that were not JSON).
        /// </summary>
        public int MalformedToolCalls
        {
            get { return _MalformedToolCalls; }
            set { _MalformedToolCalls = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Reasoning text the provider returned, or null. It is never graded.
        /// </summary>
        public string? Reasoning { get; set; }

        /// <summary>
        /// Measurements of the attempt, or null when the subject does not measure.
        /// </summary>
        public SubjectExchange? Exchange { get; set; }
    }
}
