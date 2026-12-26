namespace Waffle.Subjects
{
    using System;
    using System.Collections.Generic;
    using System.Text.Json.Serialization;
    using Waffle.Cases;

    /// <summary>
    /// The subject's reply to one request.
    /// </summary>
    public class SubjectResponse
    {
        private string _Content = "";
        private List<ToolCall> _ToolCalls = new List<ToolCall>();
        private int _MalformedToolCalls = 0;
        private string? _ProviderContent = null;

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
        /// The reply exactly as the provider sent it, as a JSON array, when it holds signed reasoning that
        /// has to go back with the next request; otherwise null. Copy it to
        /// ChatMessage.ProviderContent.
        /// Default null. Blank becomes null.
        /// </summary>
        [JsonIgnore]
        public string? ProviderContent
        {
            get { return _ProviderContent; }
            set { _ProviderContent = String.IsNullOrWhiteSpace(value) ? null : value; }
        }

        /// <summary>
        /// Whether the reply has neither text nor a tool call, not even one that could not be parsed. Reasoning alone is no answer.
        /// </summary>
        [JsonIgnore]
        public bool IsEmpty
        {
            get { return String.IsNullOrWhiteSpace(Content) && ToolCalls.Count < 1 && MalformedToolCalls < 1; }
        }

        /// <summary>
        /// Measurements of the attempt, or null when the subject does not measure.
        /// </summary>
        public SubjectExchange? Exchange { get; set; }
    }
}
