namespace Waffle.Cases
{
    /// <summary>
    /// One tool call in a reference response. Used by suite self-tests and stub models; never sent to the subject.
    /// </summary>
    public class ToolCallPlan
    {
        /// <summary>
        /// Tool name.
        /// </summary>
        public string Name { get; set; } = "";

        /// <summary>
        /// Arguments as a JSON object string.
        /// </summary>
        public string ArgumentsJson { get; set; } = "{}";

        /// <summary>
        /// Calls with the same step are issued together in one assistant message (parallel calls). Steps run in ascending order.
        /// </summary>
        public int Step { get; set; } = 0;
    }
}
