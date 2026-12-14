namespace Waffle.Cases
{
    using System.Collections.Generic;

    /// <summary>
    /// A response that fully passes the case: the tool calls to make (if any) and then the final text. Used by suite self-tests and stub models; never sent to the subject.
    /// </summary>
    public class ReferenceResponse
    {
        /// <summary>
        /// Final assistant text for the turn.
        /// </summary>
        public string Text { get; set; } = "";

        /// <summary>
        /// Tool calls to make before the final text, in step order.
        /// </summary>
        public List<ToolCallPlan> ToolCalls { get; set; } = new List<ToolCallPlan>();
    }
}
