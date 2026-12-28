namespace Waffle.Server.Core.Responses
{
    /// <summary>
    /// A connected runner that approved a pack as it is now.
    /// </summary>
    public class PackApproval
    {
        private string _RunnerId = "";
        private string _RunnerName = "";
        private string _PackName = "";

        /// <summary>
        /// Runner.
        /// </summary>
        public string RunnerId
        {
            get { return _RunnerId; }
            set { _RunnerId = value ?? ""; }
        }

        /// <summary>
        /// Name of the runner.
        /// </summary>
        public string RunnerName
        {
            get { return _RunnerName; }
            set { _RunnerName = value ?? ""; }
        }

        /// <summary>
        /// Name that the pack has in the policy of the runner.
        /// </summary>
        public string PackName
        {
            get { return _PackName; }
            set { _PackName = value ?? ""; }
        }
    }
}
