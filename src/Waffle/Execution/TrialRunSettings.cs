namespace Waffle.Execution
{
    using Waffle.Subjects;

    /// <summary>
    /// Settings for running trials.
    /// </summary>
    public class TrialRunSettings
    {
        /// <summary>
        /// Sampling settings.
        /// </summary>
        public SamplingSettings Sampling { get; set; } = new SamplingSettings();

        /// <summary>
        /// Tool loop limit per turn. Default 12.
        /// </summary>
        public int MaxToolIterations { get; set; } = 12;

        /// <summary>
        /// Folder for harness sandboxes, or null for the system temp folder.
        /// </summary>
        public string? SandboxRoot { get; set; } = null;

        /// <summary>
        /// Keep harness sandboxes.
        /// </summary>
        public bool KeepSandboxes { get; set; } = false;

        /// <summary>
        /// True to offer tools (tool mode is not off).
        /// </summary>
        public bool ToolsEnabled { get; set; } = true;

        /// <summary>
        /// A copy of these settings with a different tool loop limit.
        /// </summary>
        /// <param name="maxToolIterations">Tool loop limit.</param>
        /// <returns>New settings.</returns>
        public TrialRunSettings WithMaxToolIterations(int maxToolIterations)
        {
            return new TrialRunSettings { Sampling = Sampling, MaxToolIterations = maxToolIterations, SandboxRoot = SandboxRoot, KeepSandboxes = KeepSandboxes, ToolsEnabled = ToolsEnabled };
        }
    }
}
