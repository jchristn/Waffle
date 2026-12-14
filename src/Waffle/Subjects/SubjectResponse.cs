namespace Waffle.Subjects
{
    using System.Collections.Generic;
    using Waffle.Cases;

    /// <summary>
    /// The subject's reply to one request.
    /// </summary>
    public class SubjectResponse
    {
        /// <summary>
        /// Text content. Never null.
        /// </summary>
        public string Content { get; set; } = "";

        /// <summary>
        /// Tool calls requested. Empty when none.
        /// </summary>
        public List<ToolCall> ToolCalls { get; set; } = new List<ToolCall>();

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
        public int MalformedToolCalls { get; set; } = 0;
    }
}
