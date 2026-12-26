namespace Waffle.Packs
{
    using System;
    using System.Collections.Generic;
    using Waffle.Configuration;
    using Waffle.Hosting;
    using Waffle.Subjects;
    using Waffle.Telemetry;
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
        private List<string> _SecretValues = new List<string>();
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
        /// plan is left out. They are not recorded again. A host that continues a run more than once gives each part a higher
        /// Telemetry.Part, so that the records get ids of their own; the first continuation may leave it at 0. Default empty,
        /// not null.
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

        /// <summary>
        /// Values that must never appear in a record, such as API keys. Never null and without null items. Default empty.
        /// </summary>
        public List<string> SecretValues
        {
            get { return _SecretValues; }
            set { _SecretValues = Guard.NoNulls(value); }
        }

        /// <summary>
        /// Whether endpoint hosts are left out of the records. Default false.
        /// </summary>
        public bool RedactEndpoint { get; set; } = false;

        /// <summary>
        /// How the step is recorded, or null for the defaults. A level or content choice given here replaces the one in the
        /// profile and in Settings. Secret values, prices and the endpoint setting are added. Used only with a TelemetrySink. Default null.
        /// </summary>
        public TelemetryOptions? Telemetry { get; set; }

        /// <summary>
        /// Where the records go, or null to record nothing. The sink is closed at the end and not disposed. A sink that
        /// fails or is slow never changes a result. Default null.
        /// </summary>
        public ITelemetrySink? TelemetrySink { get; set; }

        /// <summary>
        /// Whether a cancelled evaluation returns the trials that finished, with Complete false, instead of throwing
        /// OperationCanceledException. What they used is then not lost. Default false.
        /// </summary>
        public bool ReturnsPartialResult { get; set; } = false;

        /// <summary>
        /// What the limits of the whole run leave for this step, besides the limits of Settings, or null (the default) for none.
        /// They can differ in whether they count the judge.
        /// </summary>
        public RunLimits? RunLimits { get; set; } = null;

        /// <summary>
        /// Recorder of the run that contains this step, or null when the step is a run of its own.
        /// </summary>
        internal TelemetryRecorder? Recorder { get; set; }

        internal PackEvaluationRequest Copy()
        {
            return (PackEvaluationRequest)MemberwiseClone();
        }
    }
}
