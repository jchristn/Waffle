namespace Waffle.Subjects
{
    /// <summary>
    /// One agent episode for a harness subject.
    /// </summary>
    public class EpisodeRequest
    {
        /// <summary>
        /// Prompt for the agent. Passed through stdin or a file, never a shell-interpreted argument.
        /// </summary>
        public string Prompt { get; set; } = "";

        /// <summary>
        /// System prompt, prepended to the prompt when the harness has no separate option.
        /// </summary>
        public string? System { get; set; }

        /// <summary>
        /// Working directory for the agent, already seeded with fixture files.
        /// </summary>
        public string SandboxDirectory { get; set; } = "";

        /// <summary>
        /// True to continue the previous episode in the same sandbox (multi-turn), when the adapter supports it.
        /// </summary>
        public bool Resume { get; set; } = false;

        /// <summary>
        /// Sampling settings (model and reasoning effort where the harness accepts them).
        /// </summary>
        public SamplingSettings Sampling { get; set; } = new SamplingSettings();
    }
}
