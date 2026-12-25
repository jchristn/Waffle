namespace Waffle.Packs
{
    using System;
    using System.Collections.Generic;
    using Waffle.Configuration;
    using Waffle.Hosting;
    using Waffle.Subjects;
    using Waffle.Workspaces;

    /// <summary>
    /// What to run in a pack evaluation.
    /// </summary>
    public class PackEvaluationRequest
    {
        private List<TaskPack> _Packs = new List<TaskPack>();
        private List<string> _Tasks = new List<string>();
        private IWorkspaceProvider _Workspaces = new LocalWorkspaceProvider();
        private SamplingSettings _Sampling = new SamplingSettings();
        private int _DefaultTimeoutSeconds = 3600;
        private LimiterScopeEnum _LimiterScope = LimiterScopeEnum.Request;
        private IReadOnlyDictionary<string, string> _Labels = new Dictionary<string, string>(StringComparer.Ordinal);
        private List<TaskResult> _Finished = new List<TaskResult>();

        /// <summary>
        /// Packs to run. Never null.
        /// </summary>
        /// <exception cref="ArgumentException">Null or contains null.</exception>
        public List<TaskPack> Packs
        {
            get { return _Packs; }
            set { _Packs = Guard.NoNulls(value); }
        }

        /// <summary>
        /// Tasks to run, as pack/task. Empty means all. Never null.
        /// </summary>
        /// <exception cref="ArgumentException">Null or contains null.</exception>
        public List<string> Tasks
        {
            get { return _Tasks; }
            set { _Tasks = Guard.NoNulls(value); }
        }

        /// <summary>
        /// Run profile, or null for the defaults.
        /// </summary>
        public RunProfile? Profile { get; set; }

        /// <summary>
        /// Values that replace the profile's run and step values, or null.
        /// </summary>
        public RunSettings? Settings { get; set; }

        /// <summary>
        /// Creates a workspace for each trial. Default: temporary folders on this computer.
        /// </summary>
        /// <exception cref="ArgumentNullException">Null.</exception>
        public IWorkspaceProvider Workspaces
        {
            get { return _Workspaces; }
            set { _Workspaces = Guard.NotNull(value); }
        }

        /// <summary>
        /// Sampling passed to the subject. Never null.
        /// </summary>
        /// <exception cref="ArgumentNullException">Null.</exception>
        public SamplingSettings Sampling
        {
            get { return _Sampling; }
            set { _Sampling = Guard.NotNull(value); }
        }

        /// <summary>
        /// Prices for cost estimates and the cost limit, or null.
        /// </summary>
        public PricingSettings? Pricing { get; set; }

        /// <summary>
        /// Limiter shared with other work, or null. Waiting for it does not count toward the time limit of a trial.
        /// </summary>
        public IConcurrencyLimiter? Limiter { get; set; }

        /// <summary>
        /// What one lease of Limiter covers. Request (the default): one episode of the agent. Run: the
        /// whole run, so that no other work of the limiter gets in between; the limiter is then asked once.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">Not a known value.</exception>
        public LimiterScopeEnum LimiterScope
        {
            get { return _LimiterScope; }
            set { _LimiterScope = Guard.Defined(value); }
        }

        /// <summary>
        /// Budget shared with other evaluators, or null (the default). It is asked before every episode, in
        /// addition to the limits of this request, and told the real use afterwards. Judge requests are
        /// not counted.
        /// </summary>
        public ITokenBudget? TokenBudget { get; set; }

        /// <summary>
        /// Trials that ran before an interruption. They are taken over instead of being run again, and their tokens and
        /// requests count toward the limits. Pack, Task and Trial say which they are; a trial that this request does not
        /// plan is left out. Default empty, not null.
        /// </summary>
        /// <exception cref="ArgumentNullException">Null.</exception>
        /// <exception cref="ArgumentException">An item is null.</exception>
        public List<TaskResult> Finished
        {
            get { return _Finished; }
            set { _Finished = Guard.NoNulls(value); }
        }

        /// <summary>
        /// Seconds the subject may work when neither the profile nor the manifest says so. Default 3600, minimum 1, maximum 86400.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">Out of range.</exception>
        public int DefaultTimeoutSeconds
        {
            get { return _DefaultTimeoutSeconds; }
            set { _DefaultTimeoutSeconds = Guard.Range((int?)value, 1, 86400)!.Value; }
        }

        /// <summary>
        /// Told about each finished trial, or null.
        /// </summary>
        public IProgress<TaskResult>? Progress { get; set; }

        /// <summary>
        /// Id of the run, used in its records and given to the limiter. Null, the default, makes one when records are kept.
        /// Any value is valid.
        /// </summary>
        public string? RunId { get; set; }

        /// <summary>
        /// Labels of the run, given to the limiter below those of the task and written into the records. Never null. Default empty.
        /// </summary>
        public IReadOnlyDictionary<string, string> Labels
        {
            get { return _Labels; }
            set { _Labels = Guard.NotNull(value); }
        }
    }
}
