namespace Waffle.Execution
{
    using System;
    using Waffle.Hosting;
    using Waffle.Subjects;

    /// <summary>
    /// Settings for running trials.
    /// </summary>
    public class TrialRunSettings
    {
        private SamplingSettings _Sampling = new SamplingSettings();
        private int _MaxToolIterations = 12;

        /// <summary>
        /// Sampling settings.
        /// </summary>
        public SamplingSettings Sampling
        {
            get { return _Sampling; }
            set { _Sampling = value ?? new SamplingSettings(); }
        }

        /// <summary>
        /// Tool loop limit per turn. Default 12.
        /// Minimum 1, maximum 100.
        /// </summary>
        public int MaxToolIterations
        {
            get { return _MaxToolIterations; }
            set { _MaxToolIterations = Guard.Setting(value, 1, 100); }
        }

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
        /// Retries, time limits, streaming and pacing of the requests, or null (the default) for the gateway's own.
        /// </summary>
        public RequestPolicy? Policy { get; set; }

        /// <summary>
        /// Context for every request of the trial, or null (the default).
        /// </summary>
        public RequestContext? Context { get; set; }

        /// <summary>
        /// A copy of these settings for one trial.
        /// </summary>
        internal TrialRunSettings WithContext(RequestContext context)
        {
            TrialRunSettings ret = WithMaxToolIterations(MaxToolIterations);
            ret.Context = Guard.NotNull(context, nameof(context));
            ret.Sampling = Sampling.ForTrial(Math.Max(1, context.Trial ?? 1));
            return ret;
        }

        /// <summary>
        /// A copy of these settings with a different tool loop limit.
        /// </summary>
        /// <param name="maxToolIterations">Tool loop limit. 1 to 100.</param>
        /// <returns>New settings.</returns>
        public TrialRunSettings WithMaxToolIterations(int maxToolIterations)
        {
            Guard.Setting(maxToolIterations, 1, 100, nameof(maxToolIterations));
            return new TrialRunSettings { Sampling = Sampling, MaxToolIterations = maxToolIterations, SandboxRoot = SandboxRoot, KeepSandboxes = KeepSandboxes, ToolsEnabled = ToolsEnabled, Policy = Policy, Context = Context };
        }
    }
}
