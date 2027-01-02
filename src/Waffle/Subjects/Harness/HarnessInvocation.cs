namespace Waffle.Subjects.Harness
{
    using System.Collections.Generic;
    using Waffle.Subjects.ToolServer;

    /// <summary>
    /// What an adapter needs to build a harness command line for one episode.
    /// </summary>
    public class HarnessInvocation
    {
        private string _Model = "";
        private string _SandboxDirectory = "";
        private List<string> _ExtraArguments = new List<string>();

        /// <summary>
        /// Model name, or empty to use the harness default.
        /// </summary>
        public string Model
        {
            get { return _Model; }
            set { _Model = value ?? ""; }
        }

        /// <summary>
        /// Reasoning effort (low, medium, high), or null.
        /// </summary>
        public string? ReasoningEffort { get; set; } = null;

        /// <summary>
        /// Path of the prompt file when the adapter takes the prompt from a file, otherwise null (prompt on stdin).
        /// </summary>
        public string? PromptFile { get; set; } = null;

        /// <summary>
        /// True to continue the previous episode in the same sandbox.
        /// </summary>
        public bool Resume { get; set; } = false;

        /// <summary>
        /// Sandbox folder (the working directory).
        /// </summary>
        public string SandboxDirectory
        {
            get { return _SandboxDirectory; }
            set { _SandboxDirectory = value ?? ""; }
        }

        /// <summary>
        /// MCP server with the tools of the case, or null (the default) when the harness works with its own tools.
        /// </summary>
        public ToolServerEndpoint? ToolServer { get; set; } = null;

        /// <summary>
        /// Extra literal arguments from the options, appended last.
        /// </summary>
        public List<string> ExtraArguments
        {
            get { return _ExtraArguments; }
            set { _ExtraArguments = value ?? new List<string>(); }
        }
    }
}
