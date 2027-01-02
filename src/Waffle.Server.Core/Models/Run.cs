namespace Waffle.Server.Core.Models
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.Json;
    using System.Text.Json.Serialization;
    using Waffle.Reporting;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Responses;
    using Waffle.Server.Core.Runs;

    /// <summary>
    /// One evaluation, started here or imported.
    /// </summary>
    public class Run : IEntity
    {
        private string? _Hardware = null;
        private string _Id = Ids.New(Ids.Run);
        private string _TenantId = "";
        private string _Name = "";
        private RunStateEnum _State = default;
        private RunSourceEnum _Source = default;
        private string _Executor = "automatic";
        private JsonElement? _RequestDocument = null;
        private List<string> _Selection = new List<string>();
        private List<string> _Steps = new List<string>();
        private Dictionary<string, string> _RecordNames = new Dictionary<string, string>();
        private int _Trials = 0;
        private double? _OverallScore = null;
        private double? _OverallLow = null;
        private double? _OverallHigh = null;
        private int _DimensionCount = 0;
        private int _CaseCount = 0;
        private int _TrialCount = 0;
        private int _CompletedTrials = 0;
        private int _ErrorCount = 0;
        private int _PackTrials = 0;
        private int _CompletedPackTrials = 0;
        private int _PassedPackTrials = 0;
        private int _NotApplicableCount = 0;
        private long _ChecksTotal = 0;
        private long _ChecksPassed = 0;
        private long _InputTokens = 0;
        private long _OutputTokens = 0;
        private long _Requests = 0;
        private long _Retries = 0;
        private long _JudgeRequests = 0;
        private decimal? _EstimatedCostUsd = null;
        private long _MeasurementRequests = 0;
        private long _MeasurementInputTokens = 0;
        private long _MeasurementOutputTokens = 0;
        private decimal? _MeasurementCostUsd = null;
        private long? _JudgeInputTokens = null;
        private long? _JudgeOutputTokens = null;
        private decimal? _JudgeCostUsd = null;
        private long _PackRequests = 0;
        private long _PackInputTokens = 0;
        private long _PackOutputTokens = 0;
        private decimal? _PackCostUsd = null;
        private long _EarlierRequests = 0;
        private long _EarlierInputTokens = 0;
        private long _EarlierOutputTokens = 0;
        private decimal? _EarlierCostUsd = null;
        private long _EarlierJudgeRequests = 0;
        private long _EarlierJudgeInputTokens = 0;
        private long _EarlierJudgeOutputTokens = 0;
        private decimal? _EarlierCostWithoutJudgeUsd = null;
        private string? _ReplayBlockedBy = ReplayProblems.NoReport;
        private long? _MaxTokens = null;
        private decimal? _MaxCostUsd = null;
        private long? _MaxRequests = null;
        private long _DroppedRecords = 0;
        private int? _TrialsToRepeat = null;
        private List<string> _Warnings = new List<string>();
        private List<string> _Strengths = new List<string>();
        private List<string> _Weaknesses = new List<string>();
        private List<RunMessage> _Messages = new List<RunMessage>();
        private Dictionary<string, string> _SuiteHashes = new Dictionary<string, string>();
        private Dictionary<string, string> _SuiteVersions = new Dictionary<string, string>();
        private Dictionary<string, string> _SuitePhrases = new Dictionary<string, string>();
        private int? _ContextTokens = null;
        private Dictionary<string, string> _Labels = new Dictionary<string, string>();
        private int _Epoch = 0;
        private long _LastSequence = 0;
        private DateTime? _ContentExpiredUtc = null;
        private DateTime? _QueuedUtc = null;
        private DateTime? _StartedUtc = null;
        private DateTime? _CompletedUtc = null;
        private long? _DurationMs = null;
        private double? _TokensPerSecond = null;
        private FactoryTestsEnum _FactoryTests = FactoryTestsEnum.Original;
        private List<ChangedTest> _ChangedTests = new List<ChangedTest>();
        private DateTime _UpdatedUtc = Require.Now();
        private DateTime _CreatedUtc = Require.Now();

        /// <summary>
        /// Record id with the prefix <c>run_</c>.
        /// </summary>
        public string Id
        {
            get { return _Id; }
            set { _Id = Require.NotBlank(value); }
        }

        /// <summary>
        /// Tenant.
        /// </summary>
        public string TenantId
        {
            get { return _TenantId; }
            set { _TenantId = Require.NotBlank(value); }
        }

        /// <summary>
        /// Display name.
        /// </summary>
        public string Name
        {
            get { return _Name; }
            set { _Name = Require.NotBlank(value); }
        }

        /// <summary>
        /// State.
        /// </summary>
        public RunStateEnum State
        {
            get { return _State; }
            set { _State = Require.Defined(value); }
        }

        /// <summary>
        /// Where its results came from.
        /// </summary>
        public RunSourceEnum Source
        {
            get { return _Source; }
            set { _Source = Require.Defined(value); }
        }

        /// <summary>
        /// Requested executor: <c>automatic</c>, <c>server</c> or <c>runner</c>. Default automatic.
        /// </summary>
        public string Executor
        {
            get { return _Executor; }
            set { _Executor = value ?? "automatic"; }
        }

        /// <summary>
        /// Executor that ran it.
        /// </summary>
        public string? ExecutorName { get; set; }

        /// <summary>
        /// Runner that ran it or was asked for.
        /// </summary>
        public string? RunnerId { get; set; }

        /// <summary>
        /// Subject.
        /// </summary>
        public string? SubjectId { get; set; }

        /// <summary>
        /// Judge.
        /// </summary>
        public string? JudgeId { get; set; }

        /// <summary>
        /// Profile.
        /// </summary>
        public string? ProfileId { get; set; }

        /// <summary>
        /// Run it was cloned from or replays.
        /// </summary>
        public string? ParentRunId { get; set; }

        /// <summary>
        /// User that started or imported it.
        /// </summary>
        public string? CreatedByUserId { get; set; }

        /// <summary>
        /// Key given when it was started.
        /// </summary>
        [JsonIgnore]
        public string? IdempotencyKey { get; set; }

        /// <summary>
        /// Hash of the start request, compared when the key repeats.
        /// </summary>
        [JsonIgnore]
        public string? RequestHash { get; set; }

        /// <summary>
        /// The start request, kept for clone and resume.
        /// </summary>
        [JsonIgnore]
        public JsonElement? RequestDocument
        {
            get { return _RequestDocument; }
            set { _RequestDocument = Require.Json(value); }
        }

        /// <summary>
        /// Dimensions, groups or templates asked for.
        /// </summary>
        public List<string> Selection
        {
            get { return _Selection; }
            set { _Selection = Require.NoNulls(value); }
        }

        /// <summary>
        /// What the run does: <c>behavior</c> for the cases, <c>performance</c> and <c>packs</c>, in this order and each once. Other
        /// names are left out. An imported run has what its report has. The selection says something only for a run with cases.
        /// </summary>
        public List<string> Steps
        {
            get { return _Steps; }
            set
            {
                List<string> given = Require.NoNulls(value);
                _Steps = ReportSteps.All.Where(given.Contains).ToList();
            }
        }

        /// <summary>
        /// Names, at the start of the run, of its subject, judge and runner and of the stored suites and packs in its request, by
        /// record id. They stay when a record is deleted. Null becomes empty. Any text is valid as a name.
        /// </summary>
        public Dictionary<string, string> RecordNames
        {
            get { return _RecordNames; }
            set { _RecordNames = Require.NoNulls(value); }
        }

        /// <summary>
        /// Subject name when it started.
        /// </summary>
        public string? SubjectName { get; set; }

        /// <summary>
        /// How the subject was reached.
        /// </summary>
        public string? SubjectAccess { get; set; }

        /// <summary>
        /// Provider.
        /// </summary>
        public string? Provider { get; set; }

        /// <summary>
        /// Model asked for.
        /// </summary>
        public string? Model { get; set; }

        /// <summary>
        /// Model that answered, as reported.
        /// </summary>
        public string? ServedModel { get; set; }

        /// <summary>
        /// Endpoint host.
        /// </summary>
        public string? EndpointHost { get; set; }

        /// <summary>
        /// Harness.
        /// </summary>
        public string? Harness { get; set; }

        /// <summary>
        /// Judge model.
        /// </summary>
        public string? JudgeModel { get; set; }

        /// <summary>
        /// Hash of every setting that affects results.
        /// </summary>
        public string? ConfigurationHash { get; set; }

        /// <summary>
        /// Waffle version that produced the results.
        /// </summary>
        public string? WaffleVersion { get; set; }

        /// <summary>
        /// Run id inside the report.
        /// </summary>
        public string? ReportRunId { get; set; }

        /// <summary>
        /// SHA-256 of the report.
        /// </summary>
        [JsonIgnore]
        public string? ReportHash { get; set; }

        /// <summary>
        /// Payload that holds the report.
        /// </summary>
        [JsonIgnore]
        public string? ReportPayloadId { get; set; }

        /// <summary>
        /// Whether the run has a report that can be read and exported. A run of task packs alone has none.
        /// </summary>
        public bool HasReport
        {
            get { return ReportPayloadId != null; }
        }

        /// <summary>
        /// Seed of case generation. Any value is valid.
        /// </summary>
        public int? Seed { get; set; }

        /// <summary>
        /// Trials for each case.
        /// </summary>
        public int Trials
        {
            get { return _Trials; }
            set { _Trials = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Overall score, 0 to 1.
        /// </summary>
        public double? OverallScore
        {
            get { return _OverallScore; }
            set { _OverallScore = Require.Fraction(value); }
        }

        /// <summary>
        /// Lower bound of the interval.
        /// </summary>
        public double? OverallLow
        {
            get { return _OverallLow; }
            set { _OverallLow = Require.Fraction(value); }
        }

        /// <summary>
        /// Upper bound of the interval.
        /// </summary>
        public double? OverallHigh
        {
            get { return _OverallHigh; }
            set { _OverallHigh = Require.Fraction(value); }
        }

        /// <summary>
        /// Dimensions.
        /// </summary>
        public int DimensionCount
        {
            get { return _DimensionCount; }
            set { _DimensionCount = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Cases.
        /// </summary>
        public int CaseCount
        {
            get { return _CaseCount; }
            set { _CaseCount = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Trials planned or stored.
        /// </summary>
        public int TrialCount
        {
            get { return _TrialCount; }
            set { _TrialCount = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Trials finished.
        /// </summary>
        public int CompletedTrials
        {
            get { return _CompletedTrials; }
            set { _CompletedTrials = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Trials that ended in an error.
        /// </summary>
        public int ErrorCount
        {
            get { return _ErrorCount; }
            set { _ErrorCount = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Planned trials of task packs. Minimum 0. Default 0.
        /// </summary>
        public int PackTrials
        {
            get { return _PackTrials; }
            set { _PackTrials = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Trials of task packs that finished. Minimum 0. Default 0.
        /// </summary>
        public int CompletedPackTrials
        {
            get { return _CompletedPackTrials; }
            set { _CompletedPackTrials = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Trials of task packs that passed. Minimum 0. Default 0.
        /// </summary>
        public int PassedPackTrials
        {
            get { return _PassedPackTrials; }
            set { _PassedPackTrials = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Cases that did not apply.
        /// </summary>
        public int NotApplicableCount
        {
            get { return _NotApplicableCount; }
            set { _NotApplicableCount = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Checks.
        /// </summary>
        public long ChecksTotal
        {
            get { return _ChecksTotal; }
            set { _ChecksTotal = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Checks passed.
        /// </summary>
        public long ChecksPassed
        {
            get { return _ChecksPassed; }
            set { _ChecksPassed = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Input tokens.
        /// </summary>
        public long InputTokens
        {
            get { return _InputTokens; }
            set { _InputTokens = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Output tokens.
        /// </summary>
        public long OutputTokens
        {
            get { return _OutputTokens; }
            set { _OutputTokens = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Requests.
        /// </summary>
        public long Requests
        {
            get { return _Requests; }
            set { _Requests = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Retries.
        /// </summary>
        public long Retries
        {
            get { return _Retries; }
            set { _Retries = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Judge requests. When stored conversations were judged again, those of the new judge.
        /// </summary>
        public long JudgeRequests
        {
            get { return _JudgeRequests; }
            set { _JudgeRequests = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Whether some token counts are estimates.
        /// </summary>
        public bool TokensEstimated { get; set; } = false;

        /// <summary>
        /// Estimated cost of what the model did for the cases in US dollars, or null when it is not known.
        /// </summary>
        public decimal? EstimatedCostUsd
        {
            get { return _EstimatedCostUsd; }
            set { _EstimatedCostUsd = Require.Money(value); }
        }

        /// <summary>
        /// Requests of the performance step. They are not among <see cref="Requests"/>. Minimum 0. Default 0.
        /// </summary>
        public long MeasurementRequests
        {
            get { return _MeasurementRequests; }
            set { _MeasurementRequests = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Input tokens of the performance step. They are not among <see cref="InputTokens"/>. Minimum 0. Default 0.
        /// </summary>
        public long MeasurementInputTokens
        {
            get { return _MeasurementInputTokens; }
            set { _MeasurementInputTokens = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Output tokens of the performance step. They are not among <see cref="OutputTokens"/>. Minimum 0. Default 0.
        /// </summary>
        public long MeasurementOutputTokens
        {
            get { return _MeasurementOutputTokens; }
            set { _MeasurementOutputTokens = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Estimated cost of the performance step in US dollars, or null when it is not known. It is not part of <see cref="EstimatedCostUsd"/>. Minimum 0. Default null.
        /// </summary>
        public decimal? MeasurementCostUsd
        {
            get { return _MeasurementCostUsd; }
            set { _MeasurementCostUsd = Require.Money(value); }
        }

        /// <summary>
        /// Input tokens of the judge, or null when none were measured. They are not among <see cref="InputTokens"/>. Minimum 0. Default null.
        /// </summary>
        public long? JudgeInputTokens
        {
            get { return _JudgeInputTokens; }
            set { _JudgeInputTokens = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Output tokens of the judge, or null when none were measured. They are not among <see cref="OutputTokens"/>. Minimum 0. Default null.
        /// </summary>
        public long? JudgeOutputTokens
        {
            get { return _JudgeOutputTokens; }
            set { _JudgeOutputTokens = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Estimated cost of the judge in US dollars, or null when it used nothing or its prices are not known. It is not part of <see cref="EstimatedCostUsd"/>. Minimum 0. Default null.
        /// </summary>
        public decimal? JudgeCostUsd
        {
            get { return _JudgeCostUsd; }
            set { _JudgeCostUsd = Require.Money(value); }
        }

        /// <summary>
        /// Requests of task packs that the subject reported. They are not among <see cref="Requests"/>. Minimum 0. Default 0.
        /// </summary>
        public long PackRequests
        {
            get { return _PackRequests; }
            set { _PackRequests = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Input tokens of task packs. They are not among <see cref="InputTokens"/>. Minimum 0. Default 0.
        /// </summary>
        public long PackInputTokens
        {
            get { return _PackInputTokens; }
            set { _PackInputTokens = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Output tokens of task packs. They are not among <see cref="OutputTokens"/>. Minimum 0. Default 0.
        /// </summary>
        public long PackOutputTokens
        {
            get { return _PackOutputTokens; }
            set { _PackOutputTokens = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Estimated cost of task packs in US dollars, or null when it is not known. Minimum 0. Default null.
        /// </summary>
        public decimal? PackCostUsd
        {
            get { return _PackCostUsd; }
            set { _PackCostUsd = Require.Money(value); }
        }

        /// <summary>
        /// Requests of parts of the run that were given up because it started over, those to the judge included. Minimum 0. Default 0.
        /// </summary>
        public long EarlierRequests
        {
            get { return _EarlierRequests; }
            set { _EarlierRequests = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Input tokens of parts of the run that were given up, those of the judge included. Minimum 0. Default 0.
        /// </summary>
        public long EarlierInputTokens
        {
            get { return _EarlierInputTokens; }
            set { _EarlierInputTokens = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Output tokens of parts of the run that were given up, those of the judge included. Minimum 0. Default 0.
        /// </summary>
        public long EarlierOutputTokens
        {
            get { return _EarlierOutputTokens; }
            set { _EarlierOutputTokens = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Estimated cost of parts of the run that were given up in US dollars, or null when it is not known. Minimum 0. Default null.
        /// </summary>
        public decimal? EarlierCostUsd
        {
            get { return _EarlierCostUsd; }
            set { _EarlierCostUsd = Require.Money(value); }
        }

        /// <summary>
        /// Those of <see cref="EarlierRequests"/> that went to the judge. Minimum 0. Default 0.
        /// </summary>
        public long EarlierJudgeRequests
        {
            get { return _EarlierJudgeRequests; }
            set { _EarlierJudgeRequests = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Those of <see cref="EarlierInputTokens"/> that the judge used. Minimum 0. Default 0.
        /// </summary>
        public long EarlierJudgeInputTokens
        {
            get { return _EarlierJudgeInputTokens; }
            set { _EarlierJudgeInputTokens = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Those of <see cref="EarlierOutputTokens"/> that the judge used. Minimum 0. Default 0.
        /// </summary>
        public long EarlierJudgeOutputTokens
        {
            get { return _EarlierJudgeOutputTokens; }
            set { _EarlierJudgeOutputTokens = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Estimated cost of parts of the run that were given up in US dollars, without the judge, or null when it is not known. Minimum 0. Default null.
        /// </summary>
        public decimal? EarlierCostWithoutJudgeUsd
        {
            get { return _EarlierCostWithoutJudgeUsd; }
            set { _EarlierCostWithoutJudgeUsd = Require.Money(value); }
        }

        /// <summary>
        /// All requests of the run: those of the cases, the performance step, the task packs, the judge and of parts that were given up. Minimum 0.
        /// </summary>
        public long TotalRequests
        {
            get { return RunTotals.Sum(_Requests, _MeasurementRequests, _PackRequests, _JudgeRequests, _EarlierRequests); }
        }

        /// <summary>
        /// <see cref="TotalRequests"/> without those to the judge. Minimum 0.
        /// </summary>
        public long TotalRequestsWithoutJudge
        {
            get { return RunTotals.Sum(_Requests, _MeasurementRequests, _PackRequests, _EarlierRequests - _EarlierJudgeRequests); }
        }

        /// <summary>
        /// All tokens of the run: input and output of the cases, the performance step, the task packs, the judge and of parts that were
        /// given up. Lists sort by it. Minimum 0.
        /// </summary>
        public long TotalTokens
        {
            get { return RunTotals.Sum(_InputTokens, _OutputTokens, _MeasurementInputTokens, _MeasurementOutputTokens, _PackInputTokens, _PackOutputTokens, _JudgeInputTokens ?? 0, _JudgeOutputTokens ?? 0, _EarlierInputTokens, _EarlierOutputTokens); }
        }

        /// <summary>
        /// Estimated cost of everything the run did in US dollars, or null when a part of it is not known. Lists sort by it. Minimum 0.
        /// </summary>
        public decimal? TotalCostUsd
        {
            get
            {
                decimal? ret = null;
                if (!RunTotals.Add(ref ret, _EstimatedCostUsd, _InputTokens > 0 || _OutputTokens > 0)) return null;
                if (!RunTotals.Add(ref ret, _MeasurementCostUsd, _MeasurementRequests > 0)) return null;
                if (!RunTotals.Add(ref ret, _PackCostUsd, _PackInputTokens > 0 || _PackOutputTokens > 0)) return null;
                // A judge whose use nobody measured is not free.
                if (!RunTotals.Add(ref ret, _JudgeCostUsd, _JudgeRequests > 0 || _JudgeInputTokens > 0 || _JudgeOutputTokens > 0)) return null;
                return RunTotals.Add(ref ret, _EarlierCostUsd, _EarlierInputTokens > 0 || _EarlierOutputTokens > 0) ? ret : null;
            }
        }

        /// <summary>
        /// <see cref="TotalTokens"/> without those of the judge. Minimum 0.
        /// </summary>
        public long TotalTokensWithoutJudge
        {
            get { return RunTotals.Sum(_InputTokens, _OutputTokens, _MeasurementInputTokens, _MeasurementOutputTokens, _PackInputTokens, _PackOutputTokens, _EarlierInputTokens - _EarlierJudgeInputTokens, _EarlierOutputTokens - _EarlierJudgeOutputTokens); }
        }

        /// <summary>
        /// Estimated cost of everything but the judge in US dollars, or null when a part of it is not known. It can be known when
        /// <see cref="TotalCostUsd"/> is not, because the judge has no prices. Minimum 0.
        /// </summary>
        public decimal? TotalCostWithoutJudgeUsd
        {
            get
            {
                decimal? ret = null;
                if (!RunTotals.Add(ref ret, _EstimatedCostUsd, _InputTokens > 0 || _OutputTokens > 0)) return null;
                if (!RunTotals.Add(ref ret, _MeasurementCostUsd, _MeasurementRequests > 0)) return null;
                if (!RunTotals.Add(ref ret, _PackCostUsd, _PackInputTokens > 0 || _PackOutputTokens > 0)) return null;
                return RunTotals.Add(ref ret, _EarlierCostWithoutJudgeUsd, EarlierWithoutJudge) ? ret : null;
            }
        }

        private bool EarlierWithoutJudge
        {
            get { return _EarlierInputTokens > _EarlierJudgeInputTokens || _EarlierOutputTokens > _EarlierJudgeOutputTokens; }
        }

        /// <summary>
        /// What the run used in parts that were given up, and in its last part too when that is given up now.
        /// </summary>
        /// <param name="givenUp">Whether the last part is given up.</param>
        /// <returns>A run with nothing but its earlier part.</returns>
        internal Run Spent(bool givenUp)
        {
            Run ret = new Run();
            ret.CopyEarlier(this);
            if (givenUp) ret.GiveUp(this);
            return ret;
        }

        /// <summary>
        /// Take over what another record of the run says about parts that were given up.
        /// </summary>
        /// <param name="other">Record. Not null.</param>
        internal void CopyEarlier(Run other)
        {
            Require.NotNull(other, nameof(other));
            _EarlierRequests = other._EarlierRequests;
            _EarlierInputTokens = other._EarlierInputTokens;
            _EarlierOutputTokens = other._EarlierOutputTokens;
            _EarlierCostUsd = other._EarlierCostUsd;
            _EarlierJudgeRequests = other._EarlierJudgeRequests;
            _EarlierJudgeInputTokens = other._EarlierJudgeInputTokens;
            _EarlierJudgeOutputTokens = other._EarlierJudgeOutputTokens;
            _EarlierCostWithoutJudgeUsd = other._EarlierCostWithoutJudgeUsd;
        }

        /// <summary>
        /// Add everything that a part of a run used to the earlier part of this one.
        /// </summary>
        /// <param name="part">Run whose parts are given up. It is not changed.</param>
        internal void GiveUp(Run part)
        {
            Require.NotNull(part, nameof(part));
            // The part that was earlier even then is here already.
            Run own = (Run)part.MemberwiseClone();
            own.EarlierInputTokens = 0;
            own.EarlierOutputTokens = 0;
            own.EarlierCostUsd = null;
            own.EarlierJudgeInputTokens = 0;
            own.EarlierJudgeOutputTokens = 0;
            own.EarlierCostWithoutJudgeUsd = null;
            decimal? rest = null;
            bool restKnown = RunTotals.Add(ref rest, _EarlierCostWithoutJudgeUsd, EarlierWithoutJudge) && RunTotals.Add(ref rest, own.TotalCostWithoutJudgeUsd, own.TotalTokensWithoutJudge > 0);
            _EarlierCostWithoutJudgeUsd = restKnown ? rest : null;
            _EarlierJudgeRequests = RunTotals.Sum(_EarlierJudgeRequests, part._JudgeRequests);
            _EarlierJudgeInputTokens = RunTotals.Sum(_EarlierJudgeInputTokens, part._JudgeInputTokens ?? 0);
            _EarlierJudgeOutputTokens = RunTotals.Sum(_EarlierJudgeOutputTokens, part._JudgeOutputTokens ?? 0);
            decimal? cost = own.TotalCostUsd;
            decimal? sum = null;
            bool known = RunTotals.Add(ref sum, _EarlierCostUsd, _EarlierInputTokens > 0 || _EarlierOutputTokens > 0) && RunTotals.Add(ref sum, cost, own.TotalTokens > 0);
            _EarlierCostUsd = known ? sum : null;
            _EarlierRequests = RunTotals.Sum(_EarlierRequests, part._Requests, part._MeasurementRequests, part._PackRequests, part._JudgeRequests);
            _EarlierInputTokens = RunTotals.Sum(_EarlierInputTokens, part._InputTokens, part._MeasurementInputTokens, part._PackInputTokens, part._JudgeInputTokens ?? 0);
            _EarlierOutputTokens = RunTotals.Sum(_EarlierOutputTokens, part._OutputTokens, part._MeasurementOutputTokens, part._PackOutputTokens, part._JudgeOutputTokens ?? 0);
        }

        /// <summary>
        /// Set what the current part of the run did to nothing, because it starts over.
        /// </summary>
        internal void ClearCounts()
        {
            CompletedTrials = 0;
            ErrorCount = 0;
            CompletedPackTrials = 0;
            PassedPackTrials = 0;
            ChecksTotal = 0;
            ChecksPassed = 0;
            InputTokens = 0;
            OutputTokens = 0;
            Requests = 0;
            Retries = 0;
            EstimatedCostUsd = null;
            MeasurementRequests = 0;
            MeasurementInputTokens = 0;
            MeasurementOutputTokens = 0;
            MeasurementCostUsd = null;
            PackRequests = 0;
            PackInputTokens = 0;
            PackOutputTokens = 0;
            PackCostUsd = null;
            JudgeRequests = 0;
            JudgeInputTokens = null;
            JudgeOutputTokens = null;
            JudgeCostUsd = null;
        }

        /// <summary>
        /// Token limit for the run.
        /// </summary>
        public long? MaxTokens
        {
            get { return _MaxTokens; }
            set { _MaxTokens = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Cost limit for the run in US dollars.
        /// </summary>
        public decimal? MaxCostUsd
        {
            get { return _MaxCostUsd; }
            set { _MaxCostUsd = Require.Money(value); }
        }

        /// <summary>
        /// Request limit for the run.
        /// </summary>
        public long? MaxRequests
        {
            get { return _MaxRequests; }
            set { _MaxRequests = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// <c>summary</c>, <c>standard</c> or <c>full</c>. The setting <c>runs.telemetryLevel</c> is the default and the maximum: a request above it is refused with <c>validationFailed</c>. When content storage is full, <c>full</c> becomes <c>standard</c> and the run has a warning.
        /// </summary>
        public string? TelemetryLevel { get; set; }

        /// <summary>
        /// Whether prompts, replies and output are kept. Default true.
        /// </summary>
        public bool CaptureContent { get; set; } = true;

        /// <summary>
        /// False when telemetry was lost. Default true.
        /// </summary>
        public bool TelemetryComplete { get; set; } = true;

        /// <summary>
        /// Telemetry records lost.
        /// </summary>
        public long DroppedRecords
        {
            get { return _DroppedRecords; }
            set { _DroppedRecords = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Whether every planned trial ran.
        /// </summary>
        public bool Complete { get; set; } = false;

        /// <summary>
        /// Why it is incomplete.
        /// </summary>
        public string? IncompleteReason { get; set; }

        /// <summary>
        /// Output tokens of the evaluated model in each second that cases and task packs ran, everything that ran at the same time together, or null
        /// for a run that has not ended or whose times or tokens are not known. Queues, pauses, performance measurements and the tokens of a judge are left out. Not
        /// stored: it is computed from the steps. Minimum 0, values that are not finite become null. Default null.
        /// </summary>
        public double? TokensPerSecond
        {
            get { return _TokensPerSecond; }
            set { _TokensPerSecond = value == null || !Double.IsFinite(value.Value) ? null : Math.Max(0, value.Value); }
        }

        /// <summary>
        /// Last progress of a run that is under way, as its last <c>run.progress</c> event had it, or null. Default null.
        /// </summary>
        public RunProgress? Progress { get; set; } = null;

        /// <summary>
        /// Whether the run can be continued and what that would do, or null for a run that is under way, is complete or was not looked at.
        /// </summary>
        public RunResume? Resume { get; set; } = null;

        /// <summary>
        /// Only in the answer to <c>resume</c>: errored trials that run again, because errors had ended the run. 0 when none do. Minimum 0, maximum 2147483647.
        /// </summary>
        public int? TrialsToRepeat
        {
            get { return _TrialsToRepeat; }
            set { _TrialsToRepeat = Require.Range(value, 0, 2147483647); }
        }

        /// <summary>
        /// Stable code when it failed.
        /// </summary>
        public string? ErrorCode { get; set; }

        /// <summary>
        /// Message when it failed.
        /// </summary>
        public string? ErrorMessage { get; set; }

        /// <summary>
        /// Warnings, at most 200.
        /// </summary>
        public List<string> Warnings
        {
            get { return _Warnings; }
            set { _Warnings = Require.NoNulls(value); }
        }

        /// <summary>
        /// Strengths from the report.
        /// </summary>
        public List<string> Strengths
        {
            get { return _Strengths; }
            set { _Strengths = Require.NoNulls(value); }
        }

        /// <summary>
        /// Weaknesses from the report.
        /// </summary>
        public List<string> Weaknesses
        {
            get { return _Weaknesses; }
            set { _Weaknesses = Require.NoNulls(value); }
        }

        /// <summary>
        /// Codes and values of the sentences in warnings, strengths, weaknesses and the reason why it is incomplete, matched by
        /// equal text. A sentence without a code has no entry.
        /// </summary>
        public List<RunMessage> Messages
        {
            get { return _Messages; }
            set { _Messages = Require.NoNulls(value); }
        }

        /// <summary>
        /// Suite id to SHA-256.
        /// </summary>
        public Dictionary<string, string> SuiteHashes
        {
            get { return _SuiteHashes; }
            set { _SuiteHashes = Require.NoNulls(value); }
        }

        /// <summary>
        /// Suite id to its version. Empty for a run that was stored before the server kept them.
        /// </summary>
        public Dictionary<string, string> SuiteVersions
        {
            get { return _SuiteVersions; }
            set { _SuiteVersions = Require.NoNulls(value); }
        }

        /// <summary>
        /// Id of a suite that ships with Waffle to the hash of the entries that phrase lists of your own add to its lists. Its scores are
        /// not ranked with those of the original lists. Empty for most runs.
        /// </summary>
        public Dictionary<string, string> SuitePhrases
        {
            get { return _SuitePhrases; }
            set { _SuitePhrases = Require.NoNulls(value); }
        }

        /// <summary>
        /// What the model ran on, such as <c>NVIDIA GB10</c> or <c>Ollama Cloud</c>: the hardware or the service behind the endpoint. Copied from the subject when the run was created. Null when nobody said it and the endpoint is not a known service.
        /// </summary>
        public string? Hardware
        {
            get { return _Hardware; }
            set { _Hardware = Require.MaxLength(value, 128); }
        }

        /// <summary>
        /// How the weights of the model were made smaller, such as <c>Q4_K_M</c>. Null when the endpoint does not tell.
        /// </summary>
        public string? Quantization { get; set; }

        /// <summary>
        /// Number of parameters of the model as the endpoint writes it, such as <c>30.5B</c>. Null when it does not tell.
        /// </summary>
        public string? ParameterSize { get; set; }

        /// <summary>
        /// Context window that the endpoint gives the model, in tokens. Null when it does not tell.
        /// </summary>
        public int? ContextTokens
        {
            get { return _ContextTokens; }
            set { _ContextTokens = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Free labels. Filter with <c>labelName</c> and <c>labelValue</c>.
        /// </summary>
        public Dictionary<string, string> Labels
        {
            get { return _Labels; }
            set { _Labels = Require.NoNulls(value); }
        }

        /// <summary>
        /// Machine name from the report.
        /// </summary>
        public string? Machine { get; set; }

        /// <summary>
        /// Operating system.
        /// </summary>
        public string? OperatingSystem { get; set; }

        /// <summary>
        /// Processor.
        /// </summary>
        public string? Processor { get; set; }

        /// <summary>
        /// Runtime.
        /// </summary>
        public string? Runtime { get; set; }

        /// <summary>
        /// Command line that started it.
        /// </summary>
        public string? CommandLine { get; set; }

        /// <summary>
        /// Execution attempt. Results from an older epoch are refused.
        /// </summary>
        public int Epoch
        {
            get { return _Epoch; }
            set { _Epoch = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Last telemetry batch stored in this epoch.
        /// </summary>
        public long LastSequence
        {
            get { return _LastSequence; }
            set { _LastSequence = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Whether its content is kept past retention.
        /// </summary>
        public bool Pinned { get; set; } = false;

        /// <summary>
        /// When its captured content was deleted by retention.
        /// </summary>
        public DateTime? ContentExpiredUtc
        {
            get { return _ContentExpiredUtc; }
            set { _ContentExpiredUtc = Require.Utc(value); }
        }

        /// <summary>
        /// Why another judge cannot grade its stored conversations, one of <see cref="ReplayProblems"/>, or null when one can.
        /// An unknown value becomes <c>noReport</c>. Default <c>noReport</c>.
        /// </summary>
        public string? ReplayBlockedBy
        {
            get { return _ReplayBlockedBy; }
            set { _ReplayBlockedBy = value == null || ReplayProblems.All.Contains(value) ? value : ReplayProblems.NoReport; }
        }

        /// <summary>
        /// When it was queued.
        /// </summary>
        public DateTime? QueuedUtc
        {
            get { return _QueuedUtc; }
            set { _QueuedUtc = Require.Utc(value); }
        }

        /// <summary>
        /// When it started.
        /// </summary>
        public DateTime? StartedUtc
        {
            get { return _StartedUtc; }
            set { _StartedUtc = Require.Utc(value); }
        }

        /// <summary>
        /// When it ended.
        /// </summary>
        public DateTime? CompletedUtc
        {
            get { return _CompletedUtc; }
            set { _CompletedUtc = Require.Utc(value); }
        }

        /// <summary>
        /// Duration in milliseconds.
        /// </summary>
        public long? DurationMs
        {
            get { return _DurationMs; }
            set { _DurationMs = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Last change.
        /// </summary>
        public DateTime UpdatedUtc
        {
            get { return _UpdatedUtc; }
            set { _UpdatedUtc = Require.Utc(value); }
        }

        /// <summary>
        /// When the record was created.
        /// </summary>
        public DateTime CreatedUtc
        {
            get { return _CreatedUtc; }
            set { _CreatedUtc = Require.Utc(value); }
        }

        /// <summary>
        /// Version of the tests that ship with Waffle that it uses. Later changes of a test do not reach a run.
        /// </summary>
        public FactoryTestsEnum FactoryTests
        {
            get { return _FactoryTests; }
            set { _FactoryTests = Require.Defined(value); }
        }

        /// <summary>
        /// Hash of the changes, or null with <c>original</c>. Only runs with the same value are ranked with each other.
        /// </summary>
        public string? ChangesHash { get; set; }

        /// <summary>
        /// The changed tests. Empty with <c>original</c>.
        /// </summary>
        public List<ChangedTest> ChangedTests
        {
            get { return _ChangedTests; }
            set { _ChangedTests = Require.NoNulls(value); }
        }

        /// <summary>
        /// Whether the server kept the suite files of the run when it was created. False for runs from before that, whose own suites are read when they start.
        /// </summary>
        [JsonIgnore]
        public bool TestsStored { get; set; } = false;
    }
}
