namespace Waffle.Execution
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Configuration;
    using Waffle.Hosting;
    using Waffle.Judging;
    using Waffle.Reporting;
    using Waffle.Subjects;
    using Waffle.Telemetry;

    /// <summary>
    /// The places and request rates of one run. Every scope that gives concurrency or requestsPerMinute has its own limit;
    /// a trial takes the narrowest first and the run's last, so a full narrow scope never holds a place that others
    /// could use, and no two trials can wait for each other. Thread safe.
    /// </summary>
    internal sealed class RunThrottle : IDisposable
    {
        private static readonly SettingScopeEnum[] _NarrowToWide = { SettingScopeEnum.Template, SettingScopeEnum.SubDimension, SettingScopeEnum.Dimension };
        private readonly RunConfiguration _Configuration;
        private readonly EvaluationRequest _Request;
        private readonly string _RunId;
        private readonly RunLeaseGate? _Gate;
        private readonly SemaphoreSlim _Global;
        private readonly RateLimiter _SubjectRate;
        private readonly RateLimiter _JudgeRate;
        private readonly object _Lock = new object();
        private readonly Dictionary<string, SemaphoreSlim> _Gates = new Dictionary<string, SemaphoreSlim>(StringComparer.Ordinal);
        private readonly Dictionary<string, RateLimiter> _Rates = new Dictionary<string, RateLimiter>(StringComparer.Ordinal);

        internal RunThrottle(RunConfiguration configuration, EvaluationRequest request, string runId)
        {
            _Configuration = Guard.NotNull(configuration, nameof(configuration));
            _Request = Guard.NotNull(request, nameof(request));
            _RunId = Guard.NotNull(runId, nameof(runId));
            if (request.Limiter != null && request.LimiterScope == LimiterScopeEnum.Run) _Gate = new RunLeaseGate(request.Limiter);
            int places = configuration.Behavior.Concurrency ?? 4;
            _Global = new SemaphoreSlim(places, places);
            _SubjectRate = new RateLimiter(configuration.Behavior.RequestsPerMinute);
            // A rate given for the whole run in the profile covers the subject and the judge together.
            bool shared = SharedRate(configuration, RunStepEnum.Behavior) && SharedRate(configuration, RunStepEnum.Judging);
            _JudgeRate = shared ? _SubjectRate : new RateLimiter(configuration.Judging.RequestsPerMinute);
        }

        /// <summary>
        /// Whether one lease covers the whole run.
        /// </summary>
        internal bool HoldsLease
        {
            get { return _Gate != null; }
        }

        /// <summary>
        /// The lease of the whole run, or null when each request takes its own.
        /// </summary>
        internal async Task<IDisposable?> RunLeaseAsync(CancellationToken token)
        {
            return _Gate == null ? null : await _Gate.OpenAsync(Place(SubjectHost(), RequestPurposeEnum.Subject), token).ConfigureAwait(false);
        }

        internal async Task<List<SemaphoreSlim>> EnterAsync(TemplateSettings template, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(template);
            List<SemaphoreSlim> held = new List<SemaphoreSlim>();
            try
            {
                foreach (SemaphoreSlim gate in Gates(template))
                {
                    await gate.WaitAsync(token).ConfigureAwait(false);
                    held.Add(gate);
                }
                return held;
            }
            catch (OperationCanceledException)
            {
                Leave(held);
                throw;
            }
        }

        internal static void Leave(List<SemaphoreSlim> held)
        {
            ArgumentNullException.ThrowIfNull(held);
            for (int i = held.Count - 1; i >= 0; i--) held[i].Release();
            held.Clear();
        }

        internal TrialRunSettings RunSettings(TemplateSettings template)
        {
            ArgumentNullException.ThrowIfNull(template);
            RequestPolicy policy = Policy(template.Behavior);
            policy.Pacer = Pacer(RunStepEnum.Behavior, template, _SubjectRate, RequestPurposeEnum.Subject, SubjectHost());
            return new TrialRunSettings
            {
                Sampling = SettingText.Sampling(template.Behavior),
                MaxToolIterations = template.Behavior.MaxToolIterations ?? 12,
                SandboxRoot = _Request.SandboxRoot,
                KeepSandboxes = _Request.KeepSandboxes,
                ToolsEnabled = template.ToolMode != ToolModeEnum.Off,
                Policy = policy
            };
        }

        internal JudgePanel Panel(TemplateSettings template)
        {
            ArgumentNullException.ThrowIfNull(template);
            JudgePanel panel = new JudgePanel { Judge = template.Judge, Votes = template.Judging.Votes ?? 1, VotePolicy = template.Judging.VotePolicy ?? "majority" };
            if (template.Judge == null) return panel;
            ReportJudge info = template.Judge.Info;
            RequestPolicy policy = Policy(template.Judging);
            policy.JudgeSampling = SettingText.Sampling(template.Judging);
            policy.Pacer = Pacer(RunStepEnum.Judging, template, _JudgeRate, RequestPurposeEnum.Judge, ConcurrencyRequest.HostOf(info.Endpoint, info.Provider ?? info.Model));
            panel.Policy = policy;
            return panel;
        }

        /// <inheritdoc />
        public void Dispose()
        {
            _Global.Dispose();
            foreach (SemaphoreSlim gate in _Gates.Values) gate.Dispose();
        }

        private static bool SharedRate(RunConfiguration configuration, RunStepEnum step)
        {
            ResolvedSettingInfo? row = ResolvedSettingTable.Find(configuration.Rows, step, "requestsPerMinute", null, null, null);
            return row != null && row.Value != null && row.Origin == ResolvedSettingTable.ScopeName(SettingScopeEnum.Run);
        }

        private RequestPolicy Policy(RunSettings settings)
        {
            return new RequestPolicy
            {
                MaxRetries = settings.MaxRetries,
                RetryBaseDelayMs = settings.RetryBaseDelayMs,
                AttemptTimeoutSeconds = settings.AttemptTimeoutSeconds,
                FirstOutputTimeoutSeconds = settings.FirstOutputTimeoutSeconds,
                IdleTimeoutSeconds = settings.IdleTimeoutSeconds,
                Streaming = SettingText.Streaming(settings.Streaming),
                CaptureContent = settings.CaptureContent ?? false,
                Telemetry = TelemetrySetup.Policy(settings, _Request.Telemetry?.GivenTranscripts ?? _Request.Transcripts)
            };
        }

        private RequestPacer Pacer(RunStepEnum step, TemplateSettings template, RateLimiter widest, RequestPurposeEnum purpose, string host)
        {
            List<RateLimiter> rates = new List<RateLimiter>();
            foreach (SettingScopeEnum scope in _NarrowToWide)
            {
                string name = NameOf(template, scope);
                int? rate = Given(step, scope, name)?.RequestsPerMinute;
                if (rate == null) continue;
                lock (_Lock)
                {
                    string key = step + "|" + scope + "|" + name;
                    RateLimiter? limiter;
                    if (!_Rates.TryGetValue(key, out limiter)) _Rates[key] = limiter = new RateLimiter(rate);
                    rates.Add(limiter);
                }
            }
            rates.Add(widest);
            return new RequestPacer(rates, _Gate ?? _Request.Limiter, Place(host, purpose));
        }

        private ConcurrencyRequest Place(string host, RequestPurposeEnum purpose)
        {
            return new ConcurrencyRequest { Host = host, Purpose = purpose, RunId = _RunId, Labels = new Dictionary<string, string>(_Request.Labels, StringComparer.Ordinal) };
        }

        private string SubjectHost()
        {
            SubjectInfo info = _Request.Subject!.Info;
            return ConcurrencyRequest.HostOf(info.Endpoint, info.Provider ?? info.Harness ?? info.Command ?? info.Model);
        }

        private List<SemaphoreSlim> Gates(TemplateSettings template)
        {
            List<SemaphoreSlim> gates = new List<SemaphoreSlim>();
            foreach (SettingScopeEnum scope in _NarrowToWide)
            {
                string name = NameOf(template, scope);
                int? places = Given(RunStepEnum.Behavior, scope, name)?.Concurrency;
                if (places == null) continue;
                lock (_Lock)
                {
                    string key = scope + "|" + name;
                    SemaphoreSlim? gate;
                    if (!_Gates.TryGetValue(key, out gate)) _Gates[key] = gate = new SemaphoreSlim(places.Value, places.Value);
                    gates.Add(gate);
                }
            }
            gates.Add(_Global);
            return gates;
        }

        private RunSettings? Given(RunStepEnum step, SettingScopeEnum scope, string name)
        {
            StepProfile? profile;
            return _Configuration.Profile.Steps.TryGetValue(step, out profile) && profile != null ? profile.Find(scope, name) : null;
        }

        private static string NameOf(TemplateSettings template, SettingScopeEnum scope)
        {
            return scope == SettingScopeEnum.Template ? template.Template : scope == SettingScopeEnum.SubDimension ? template.SubDimension : template.Dimension;
        }
    }
}
