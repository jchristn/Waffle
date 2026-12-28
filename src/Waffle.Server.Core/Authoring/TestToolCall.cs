namespace Waffle.Server.Core.Authoring
{
    /// <summary>
    /// A tool call that a correct run makes.
    /// </summary>
    public class TestToolCall
    {
        private string _Name = "";
        private string _ArgumentsJson = "{}";
        private int _Step = 0;

        /// <summary>
        /// Tool. At most 256 characters.
        /// </summary>
        public string Name
        {
            get { return _Name; }
            set { _Name = TestLimits.Name(value) ?? ""; }
        }

        /// <summary>
        /// Arguments, a JSON object as text. Default <c>{}</c>. At most 1,000,000 characters.
        /// </summary>
        public string ArgumentsJson
        {
            get { return _ArgumentsJson; }
            set { _ArgumentsJson = TestLimits.Text(value) ?? "{}"; }
        }

        /// <summary>
        /// Calls with the same step are made together, and steps run in ascending order. 0 to 100,000.
        /// </summary>
        public int Step
        {
            get { return _Step; }
            set { _Step = Require.Range(value, 0, 100000); }
        }
    }
}
