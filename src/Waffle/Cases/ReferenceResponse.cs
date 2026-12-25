namespace Waffle.Cases
{
    using System.Collections.Generic;

    /// <summary>
    /// A response that fully passes the case: the tool calls to make (if any) and then the final text. Used by suite self-tests and stub models; never sent to the subject.
    /// </summary>
    public class ReferenceResponse
    {
        private string _Text = "";
        private List<ToolCallPlan> _ToolCalls = new List<ToolCallPlan>();

        /// <summary>
        /// Final assistant text for the turn.
        /// </summary>
        public string Text
        {
            get { return _Text; }
            set { _Text = value ?? ""; }
        }

        /// <summary>
        /// Tool calls to make before the final text, in step order.
        /// </summary>
        public List<ToolCallPlan> ToolCalls
        {
            get { return _ToolCalls; }
            set { _ToolCalls = value ?? new List<ToolCallPlan>(); }
        }
    }
}
