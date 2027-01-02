namespace Waffle.Subjects
{
    using Waffle.Hosting;
    using Waffle.Subjects.ToolServer;
    using Waffle.Workspaces;

    /// <summary>
    /// One agent episode for a harness subject.
    /// </summary>
    public class EpisodeRequest
    {
        private string _Prompt = "";
        private int? _AttemptTimeoutSeconds = null;
        private string _SandboxDirectory = "";
        private SamplingSettings _Sampling = new SamplingSettings();
        private IWorkspace? _Workspace = null;

        /// <summary>
        /// Prompt for the agent. Passed through stdin or a file, never a shell-interpreted argument.
        /// </summary>
        public string Prompt
        {
            get { return _Prompt; }
            set { _Prompt = value ?? ""; }
        }

        /// <summary>
        /// System prompt, prepended to the prompt when the harness has no separate option.
        /// </summary>
        public string? System { get; set; }

        /// <summary>
        /// Working directory for the agent, already seeded with fixture files. When it is not set, this is the local folder
        /// of <see cref="Workspace"/>, or empty when that has none.
        /// </summary>
        public string SandboxDirectory
        {
            get { return _SandboxDirectory.Length > 0 ? _SandboxDirectory : _Workspace?.LocalPath ?? ""; }
            set { _SandboxDirectory = value ?? ""; }
        }

        /// <summary>
        /// Workspace the agent works in, or null when the caller only gives a folder. A subject that runs agents on another
        /// computer uses this instead of <see cref="SandboxDirectory"/>.
        /// </summary>
        public IWorkspace? Workspace
        {
            get { return _Workspace; }
            set { _Workspace = value; }
        }

        /// <summary>
        /// MCP server with the simulated tools of the case, or null (the default) when the agent works with its own tools in the
        /// sandbox. Given only to subjects with the capability ToolServer, which then let the agent use these tools and no
        /// others. Address and token are valid for this episode only.
        /// </summary>
        public ToolServerEndpoint? ToolServer { get; set; }

        /// <summary>
        /// Where the episode belongs, for the host's own subject, or null (the default) when nobody said. Never pass it on to the
        /// model or agent.
        /// </summary>
        public RequestContext? Context { get; set; }

        /// <summary>
        /// True to continue the previous episode in the same sandbox (multi-turn), when the adapter supports it.
        /// </summary>
        public bool Resume { get; set; } = false;

        /// <summary>
        /// Sampling settings (model and reasoning effort where the harness accepts them).
        /// </summary>
        public SamplingSettings Sampling
        {
            get { return _Sampling; }
            set { _Sampling = value ?? new SamplingSettings(); }
        }

        /// <summary>
        /// Longest the episode may take, or null (the default) for the harness's own episode timeout.
        /// Minimum 1, maximum 7200.
        /// </summary>
        public int? AttemptTimeoutSeconds
        {
            get { return _AttemptTimeoutSeconds; }
            set { _AttemptTimeoutSeconds = Guard.Range(value, 1, 7200); }
        }
    }
}
