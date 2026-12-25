namespace Waffle.Subjects
{
    /// <summary>
    /// One agent episode for a harness subject.
    /// </summary>
    public class EpisodeRequest
    {
        private string _Prompt = "";
        private int? _AttemptTimeoutSeconds = null;
        private string _SandboxDirectory = "";
        private SamplingSettings _Sampling = new SamplingSettings();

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
        /// Working directory for the agent, already seeded with fixture files.
        /// </summary>
        public string SandboxDirectory
        {
            get { return _SandboxDirectory; }
            set { _SandboxDirectory = value ?? ""; }
        }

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
