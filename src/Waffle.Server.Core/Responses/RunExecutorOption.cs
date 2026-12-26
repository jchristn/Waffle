namespace Waffle.Server.Core.Responses
{
    /// <summary>
    /// An executor and whether it can do the run.
    /// </summary>
    public class RunExecutorOption
    {
        private string _Executor = "";
        private string _Name = "";

        /// <summary>
        /// <c>server</c> or <c>runner</c>.
        /// </summary>
        public string Executor
        {
            get { return _Executor; }
            set { _Executor = value ?? ""; }
        }

        /// <summary>
        /// Runner.
        /// </summary>
        public string? RunnerId { get; set; }

        /// <summary>
        /// Name.
        /// </summary>
        public string Name
        {
            get { return _Name; }
            set { _Name = value ?? ""; }
        }

        /// <summary>
        /// Whether it can run it now.
        /// </summary>
        public bool Eligible { get; set; } = false;

        /// <summary>
        /// Why not.
        /// </summary>
        public string? Reason { get; set; }

        /// <summary>
        /// Command that allows the work, to run on the computer of the runner, or null when no command does.
        /// </summary>
        public string? Remedy { get; set; }
    }
}
