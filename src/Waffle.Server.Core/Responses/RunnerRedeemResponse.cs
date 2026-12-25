namespace Waffle.Server.Core.Responses
{
    /// <summary>
    /// The new runner. The credential is shown only here.
    /// </summary>
    public class RunnerRedeemResponse
    {
        private string _RunnerId = "";
        private string _Name = "";
        private string _Credential = "";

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
        public string Name
        {
            get { return _Name; }
            set { _Name = value ?? ""; }
        }

        /// <summary>
        /// Secret for the runner link.
        /// </summary>
        public string Credential
        {
            get { return _Credential; }
            set { _Credential = value ?? ""; }
        }
    }
}
