namespace Waffle.Performance
{
    using System;
    using System.Collections.Generic;
    using Waffle.Configuration;
    using Waffle.Hosting;
    using Waffle.Subjects;
    using Waffle.Telemetry;

    /// <summary>
    /// What to measure. Settings such as repetitions, input sizes, timeouts and limits come from the run profile and the
    /// explicit settings, resolved for the performance step and each probe.
    /// </summary>
    public class PerformanceRequest
    {
        private List<string>? _Probes = null;
        private int? _Seed = null;
        private PricingSettings _Pricing = new PricingSettings();
        private IReadOnlyDictionary<string, string> _Labels = new Dictionary<string, string>(StringComparer.Ordinal);
        private List<string> _SecretValues = new List<string>();
        private TimeoutSuggestionSettings _TimeoutSuggestions = new TimeoutSuggestionSettings();
        private int? _MaxConcurrency = null;
        private int _StopAfterFailures = 3;
        private int _StopAfterUnreachable = 3;
        private double _MinimumRateWindowMs = 10;
        private LimiterScopeEnum _LimiterScope = LimiterScopeEnum.Request;
        private TimeProvider _TimeProvider = TimeProvider.System;

        /// <summary>
        /// The model to measure. Required. It is not disposed.
        /// </summary>
        public ISubject? Subject { get; set; }

        /// <summary>
        /// Run profile, or null for the defaults.
        /// </summary>
        public RunProfile? Profile { get; set; }

        /// <summary>
        /// Values given for this request, or null. They replace the profile's run and step values and leave its probe
        /// values in place.
        /// </summary>
        public RunSettings? Settings { get; set; }

        /// <summary>
        /// Probes to run, by name (see PerformanceProbes), or null for all but cached. The cached probe also runs when the
        /// profile sets enabled to true for it.
        /// </summary>
        public List<string>? Probes
        {
            get { return _Probes; }
            set
            {
                if (value == null)
                {
                    _Probes = null;
                    return;
                }
                if (value.Count < 1) throw new ArgumentException("Probes must name at least one probe, or be null.", nameof(Probes));
                foreach (string p in value) PerformanceProbes.Checked(Guard.NotBlank(p, nameof(Probes)), nameof(Probes));
                _Probes = new List<string>(value);
            }
        }

        /// <summary>
        /// Seed of the prompts, or null to draw one. Give one only to repeat the exact prompts: a server that still has them
        /// in its prompt cache then answers faster.
        /// Minimum 0, maximum 2147483647.
        /// </summary>
        public int? Seed
        {
            get { return _Seed; }
            set { _Seed = Guard.Range(value, 0, Int32.MaxValue); }
        }

        /// <summary>
        /// Prices for the cost estimate and limits.maxCostUsd.
        /// Not null.
        /// </summary>
        public PricingSettings Pricing
        {
            get { return _Pricing; }
            set { _Pricing = Guard.NotNull(value); }
        }

        /// <summary>
        /// Limiter shared with other work, or null. Timed requests hold an exclusive lease for the host: one for each
        /// attempt, or one for a whole workload that sends simultaneous requests.
        /// </summary>
        public IConcurrencyLimiter? Limiter { get; set; }

        /// <summary>
        /// What one lease of Limiter covers. Request (the default): as Limiter says. Run: the
        /// whole run, so that no other work of the limiter gets in between; the limiter is then asked once.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">Not a known value.</exception>
        public LimiterScopeEnum LimiterScope
        {
            get { return _LimiterScope; }
            set { _LimiterScope = Guard.Defined(value); }
        }

        /// <summary>
        /// Budget shared with other evaluators, or null (the default). It is asked before every request to the subject, in
        /// addition to the limits of this request, and told the real use afterwards.
        /// </summary>
        public ITokenBudget? TokenBudget { get; set; }

        /// <summary>
        /// Run id for the limiter and the result, or null.
        /// </summary>
        public string? RunId { get; set; }

        /// <summary>
        /// Labels passed to the limiter.
        /// Not null.
        /// </summary>
        public IReadOnlyDictionary<string, string> Labels
        {
            get { return _Labels; }
            set { _Labels = Guard.NotNull(value); }
        }

        /// <summary>
        /// Values to remove from error messages.
        /// Not null, contains no null.
        /// </summary>
        public List<string> SecretValues
        {
            get { return _SecretValues; }
            set { _SecretValues = Guard.NoNulls(value); }
        }

        /// <summary>
        /// Whether to hide the endpoint's host in the result.
        /// </summary>
        public bool RedactEndpoint { get; set; } = false;

        /// <summary>
        /// Multipliers and bounds of the timeout suggestions.
        /// Not null.
        /// </summary>
        public TimeoutSuggestionSettings TimeoutSuggestions
        {
            get { return _TimeoutSuggestions; }
            set { _TimeoutSuggestions = Guard.NotNull(value); }
        }

        /// <summary>
        /// Leave a workload when this many iterations in a row failed after their retries. When nothing has succeeded by
        /// then, the whole measurement stops. 0 never stops.
        /// Default 3, minimum 0, maximum 10000.
        /// </summary>
        public int StopAfterFailures
        {
            get { return _StopAfterFailures; }
            set { _StopAfterFailures = Guard.Setting(value, 0, 10000); }
        }

        /// <summary>
        /// Stop the whole measurement after this many attempts in series that could not connect at all, because the connection
        /// was refused or the host is not known. 0 never stops for this reason. Once the endpoint has answered, it takes at
        /// least two iterations with all their retries.
        /// Default 3, minimum 0, maximum 10000.
        /// </summary>
        public int StopAfterUnreachable
        {
            get { return _StopAfterUnreachable; }
            set { _StopAfterUnreachable = Guard.Setting(value, 0, 10000); }
        }

        /// <summary>
        /// Most simultaneous requests the host allows, or null (the default) for no limit. A workload that needs more is
        /// skipped, and the result says so: with fewer requests it would measure something else.
        /// Minimum 1, maximum 1024.
        /// </summary>
        public int? MaxConcurrency
        {
            get { return _MaxConcurrency; }
            set { _MaxConcurrency = Guard.Setting(value, 1, 1024); }
        }

        /// <summary>
        /// Receives progress when the measurement is a step of an evaluation, or null (the default). Called after each
        /// attempt, from several threads with simultaneous requests. A progress given to PerformanceEvaluator.RunAsync is
        /// used instead.
        /// </summary>
        public IProgress<PerformanceProgress>? Progress { get; set; }

        /// <summary>
        /// Shortest time between first and last output that gives an output rate. Below it the endpoint sent its answer at
        /// once, and a rate would describe the network.
        /// Default 10, minimum 0, maximum 60000.
        /// </summary>
        public double MinimumRateWindowMs
        {
            get { return _MinimumRateWindowMs; }
            set { _MinimumRateWindowMs = Guard.Setting(value, 0, 60000); }
        }

        /// <summary>
        /// Clock for offsets, pauses and time limits. Default the system clock.
        /// Not null.
        /// </summary>
        public TimeProvider TimeProvider
        {
            get { return _TimeProvider; }
            set { _TimeProvider = Guard.NotNull(value); }
        }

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
        /// Recorder of the run that contains this step, or null when the step is a run of its own.
        /// </summary>
        internal TelemetryRecorder? Recorder { get; set; }

        internal PerformanceRequest Copy()
        {
            return (PerformanceRequest)MemberwiseClone();
        }
    }
}
