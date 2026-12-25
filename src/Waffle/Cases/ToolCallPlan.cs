namespace Waffle.Cases
{
    /// <summary>
    /// One tool call in a reference response. Used by suite self-tests and stub models; never sent to the subject.
    /// </summary>
    public class ToolCallPlan
    {
        private string _Name = "";
        private string _ArgumentsJson = "{}";
        private int _Step = 0;

        /// <summary>
        /// Tool name.
        /// </summary>
        public string Name
        {
            get { return _Name; }
            set { _Name = value ?? ""; }
        }

        /// <summary>
        /// Arguments as a JSON object string.
        /// </summary>
        public string ArgumentsJson
        {
            get { return _ArgumentsJson; }
            set { _ArgumentsJson = value ?? "{}"; }
        }

        /// <summary>
        /// Calls with the same step are issued together in one assistant message (parallel calls). Steps run in ascending order.
        /// </summary>
        public int Step
        {
            get { return _Step; }
            set { _Step = Guard.AtLeastZero(value); }
        }
    }
}
