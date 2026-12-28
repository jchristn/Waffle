namespace Waffle.Execution
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Cases;
    using Waffle.Catalog;
    using Waffle.Graders;
    using Waffle.Judging;
    using Waffle.Performance;
    using Waffle.Reporting;
    using Waffle.Scoring;

    /// <summary>
    /// Thread-safe accumulator of trial results during a run, with progress snapshots.
    /// </summary>
    public class RunState
    {
        private readonly object _Lock = new object();
        private readonly JudgeMeter _Judge = new JudgeMeter();
        private readonly HashSet<string> _TooLong = new HashSet<string>(StringComparer.Ordinal);
        private readonly Dictionary<string, TrialResult[]> _Trials = new Dictionary<string, TrialResult[]>(StringComparer.Ordinal);
        private readonly Dictionary<string, TrialTranscript> _Transcripts = new Dictionary<string, TrialTranscript>(StringComparer.Ordinal);
        private readonly Dictionary<string, DimensionProgress> _Dimensions = new Dictionary<string, DimensionProgress>(StringComparer.Ordinal);
        private readonly List<string> _DimensionOrder = new List<string>();
        private int _Total = 0;
        private int _Completed = 0;
        private int _Active = 0;
        private int _Errors = 0;
        private int _Graded = 0;
        private long _Checks = 0;
        private long _ChecksPassed = 0;
        private string? _ToolsUnsupportedReason = null;
        private readonly List<CaseInstance> _Cases;
        private string? _LastError = null;
        private int _SameErrorRun = 0;
        private bool _AnySuccess = false;
        private ReportMessage? _Stopped = null;

        /// <summary>
        /// Case id to not-applicable reason (null when applicable).
        /// </summary>
        public Dictionary<string, string?> NotApplicable { get; }

        /// <summary>
        /// True once the budget tripped.
        /// </summary>
        public bool BudgetExceeded { get; set; } = false;

        /// <summary>
        /// True once the run reached its time limit.
        /// </summary>
        public bool RunTimedOut { get; set; } = false;

        /// <summary>
        /// True once the behavior step reached its time limit.
        /// </summary>
        public bool StepTimedOut { get; set; } = false;

        /// <summary>
        /// Called once when the early-stop rule trips; the evaluator cancels the remaining trials.
        /// </summary>
        public Action? OnStop { get; set; } = null;

        /// <summary>
        /// Set when the subject said the model does not support tool calling: the reason given to every case that
        /// needs tools from then on.
        /// </summary>
        public string? ToolsUnsupportedReason
        {
            get
            {
                lock (_Lock) return _ToolsUnsupportedReason;
            }
            set
            {
                lock (_Lock)
                {
                    if (_ToolsUnsupportedReason == null) _ToolsUnsupportedReason = value;
                }
            }
        }

        /// <summary>
        /// Why the run was stopped early because every trial failed the same way, or null.
        /// </summary>
        public string? StoppedReason
        {
            get
            {
                lock (_Lock) return _Stopped?.Text;
            }
        }

        // What the judges used, with what they used before an interruption.
        internal JudgeMeter Judge
        {
            get { return _Judge; }
            init { _Judge = Guard.NotNull(value); }
        }

        // Requests to judges so far. The judges count them, not the trials.
        internal Func<long>? JudgeRequests { get; set; } = null;

        // The window that decided which cases fit, and the ids of those that did not.
        internal ContextWindowFinding? ContextWindow { get; init; } = null;

        internal HashSet<string> TooLong
        {
            get { return _TooLong; }
            init { _TooLong = Guard.NotNull(value); }
        }

        internal ReportMessage? Stopped
        {
            get
            {
                lock (_Lock) return _Stopped;
            }
        }

        /// <summary>
        /// Record a finished trial for the early-stop rule. Returns true once, when the run should stop: limit trials
        /// in a row failed with the same error and no trial has succeeded yet. Thread safe.
        /// </summary>
        /// <param name="error">The trial's error, or null when it was graded.</param>
        /// <param name="limit">Identical failures that stop the run; 0 never stops.</param>
        /// <returns>True when the caller should stop the run now.</returns>
        public bool RecordForEarlyStop(string? error, int limit)
        {
            lock (_Lock)
            {
                if (error == null)
                {
                    _AnySuccess = true;
                    _SameErrorRun = 0;
                    return false;
                }
                if (limit <= 0 || _AnySuccess || _Stopped != null) return false;
                if (String.Equals(error, _LastError, StringComparison.Ordinal)) _SameErrorRun++;
                else
                {
                    _LastError = error;
                    _SameErrorRun = 1;
                }
                if (_SameErrorRun < limit) return false;
                _Stopped = ReportMessages.SameError(_SameErrorRun, error);
                return true;
            }
        }

        /// <summary>
        /// Mark a case not applicable after the run started: its trials leave the totals and the counts, and later
        /// results for it are ignored. Thread safe.
        /// </summary>
        /// <param name="testCase">Case. Not null.</param>
        /// <param name="reason">Reason. Not null.</param>
        public void MarkNotApplicable(CaseInstance testCase, string reason)
        {
            ArgumentNullException.ThrowIfNull(testCase);
            ArgumentNullException.ThrowIfNull(reason);
            lock (_Lock)
            {
                NotApplicable[testCase.CaseId] = reason;
                TrialResult[]? arr;
                if (!_Trials.TryGetValue(testCase.CaseId, out arr)) return;
                _Trials.Remove(testCase.CaseId);
                DimensionProgress dp = _Dimensions[testCase.Dimension];
                dp.TotalTrials -= arr.Length;
                _Total -= arr.Length;
                foreach (TrialResult r in arr)
                {
                    CountChecks(r, -1);
                    if (r.Status != TrialStatusEnum.NotRun)
                    {
                        _Completed--;
                        dp.CompletedTrials--;
                    }
                    if (r.Status == TrialStatusEnum.Error)
                    {
                        _Errors--;
                        dp.Errors--;
                    }
                    if (r.Status == TrialStatusEnum.Graded)
                    {
                        _Graded--;
                        dp.GradedTrials--;
                        dp.ScoreSum -= r.Score;
                    }
                }
                foreach (string key in _Transcripts.Keys.Where(k => k.StartsWith(testCase.CaseId + "#", StringComparison.Ordinal)).ToList()) _Transcripts.Remove(key);
            }
        }

        /// <summary>
        /// Errored trials.
        /// </summary>
        public int Errors
        {
            get
            {
                lock (_Lock) return _Errors;
            }
        }

        /// <summary>
        /// Graded trials.
        /// </summary>
        public int Graded
        {
            get
            {
                lock (_Lock) return _Graded;
            }
        }

        /// <summary>
        /// Instantiate the state.
        /// </summary>
        /// <param name="cases">Cases.</param>
        /// <param name="notApplicable">Not-applicable reasons by case id.</param>
        /// <param name="trials">Trials per case, at least 1.</param>
        /// <exception cref="ArgumentOutOfRangeException">Trials is below 1.</exception>
        public RunState(List<CaseInstance> cases, Dictionary<string, string?> notApplicable, int trials)
            : this(cases, notApplicable, Always(trials))
        {
        }

        /// <summary>
        /// Instantiate with a number of trials that can differ by case.
        /// </summary>
        /// <param name="cases">Cases. Not null.</param>
        /// <param name="notApplicable">Reason per case id, null when applicable. Not null.</param>
        /// <param name="trialsOf">Trials of a case, at least 1. Not null.</param>
        public RunState(List<CaseInstance> cases, Dictionary<string, string?> notApplicable, Func<CaseInstance, int> trialsOf)
        {
            ArgumentNullException.ThrowIfNull(trialsOf);
            Guard.NoNulls(cases, nameof(cases));
            ArgumentNullException.ThrowIfNull(notApplicable);
            NotApplicable = notApplicable;
            _Cases = cases;
            foreach (CaseInstance c in cases)
            {
                DimensionProgress? dp;
                if (!_Dimensions.TryGetValue(c.Dimension, out dp))
                {
                    dp = new DimensionProgress { Dimension = c.Dimension };
                    _Dimensions[c.Dimension] = dp;
                    _DimensionOrder.Add(c.Dimension);
                }
                if (notApplicable[c.CaseId] != null) continue;
                int trials = Guard.Range(trialsOf(c), 1, Int32.MaxValue, nameof(trialsOf))!.Value;
                TrialResult[] arr = new TrialResult[trials];
                for (int i = 0; i < trials; i++) arr[i] = new TrialResult { Trial = i + 1, Status = TrialStatusEnum.NotRun };
                _Trials[c.CaseId] = arr;
                dp.TotalTrials += trials;
                _Total += trials;
            }
        }

        /// <summary>
        /// Record a finished trial.
        /// </summary>
        /// <param name="testCase">Case.</param>
        /// <param name="result">Result.</param>
        /// <param name="transcript">Transcript or null.</param>
        /// <param name="retention">Transcript retention.</param>
        public void Complete(CaseInstance testCase, TrialResult result, TrialTranscript? transcript, TranscriptRetentionEnum retention)
        {
            ArgumentNullException.ThrowIfNull(testCase);
            ArgumentNullException.ThrowIfNull(result);
            Guard.Defined(retention, nameof(retention));
            lock (_Lock)
            {
                TrialResult[]? arr;
                if (!_Trials.TryGetValue(testCase.CaseId, out arr)) return;
                if (result.Trial < 1 || result.Trial > arr.Length) return;
                CountChecks(arr[result.Trial - 1], -1);
                arr[result.Trial - 1] = result;
                CountChecks(result, 1);
                DimensionProgress dp = _Dimensions[testCase.Dimension];
                if (result.Status != TrialStatusEnum.NotRun)
                {
                    _Completed++;
                    dp.CompletedTrials++;
                }
                if (result.Status == TrialStatusEnum.Error)
                {
                    _Errors++;
                    dp.Errors++;
                }
                if (result.Status == TrialStatusEnum.Graded)
                {
                    _Graded++;
                    dp.GradedTrials++;
                    dp.ScoreSum += result.Score;
                }
                bool keep = Retain(result, transcript, retention);
                if (keep) _Transcripts[testCase.CaseId + "#" + result.Trial] = transcript!;
            }
        }

        /// <summary>
        /// Trials of a case in order.
        /// </summary>
        /// <param name="caseId">Case id.</param>
        /// <returns>Trials.</returns>
        public List<TrialResult> TrialsOf(string caseId)
        {
            ArgumentNullException.ThrowIfNull(caseId);
            lock (_Lock)
            {
                TrialResult[]? arr;
                return _Trials.TryGetValue(caseId, out arr) ? arr.ToList() : new List<TrialResult>();
            }
        }

        /// <summary>
        /// Retained transcript of a trial, or null.
        /// </summary>
        /// <param name="caseId">Case id.</param>
        /// <param name="trial">Trial number. Any value is valid.</param>
        /// <returns>Transcript or null.</returns>
        public TrialTranscript? TranscriptOf(string caseId, int trial)
        {
            ArgumentNullException.ThrowIfNull(caseId);
            lock (_Lock)
            {
                TrialTranscript? t;
                return _Transcripts.TryGetValue(caseId + "#" + trial, out t) ? t : null;
            }
        }

        // A trial is active from its first request until its result is recorded.
        internal void Started()
        {
            lock (_Lock) _Active++;
        }

        internal void Ended()
        {
            lock (_Lock) _Active--;
        }

        /// <summary>
        /// A progress snapshot.
        /// </summary>
        /// <param name="phase">Phase.</param>
        /// <param name="budget">Budget for usage.</param>
        /// <param name="message">Latest event or null.</param>
        /// <returns>Snapshot.</returns>
        public EvaluationProgress Snapshot(EvaluationPhaseEnum phase, RunBudget budget, string? message)
        {
            ArgumentNullException.ThrowIfNull(budget);
            Guard.Defined(phase, nameof(phase));
            lock (_Lock)
            {
                EvaluationProgress p = new EvaluationProgress
                {
                    Phase = phase,
                    TotalTrials = _Total,
                    CompletedTrials = _Completed,
                    ActiveTrials = _Active,
                    Errors = _Errors,
                    ChecksTotal = _Checks,
                    ChecksPassed = _ChecksPassed,
                    JudgeRequests = JudgeRequests?.Invoke() ?? 0,
                    JudgeInputTokens = Judge.InputTokens,
                    JudgeOutputTokens = Judge.OutputTokens,
                    JudgeCostUsd = Judge.CostUsd,
                    Requests = budget.Requests,
                    Retries = budget.Retries,
                    InputTokens = budget.InputTokens,
                    OutputTokens = budget.OutputTokens,
                    EstimatedCostUsd = budget.CostUsd,
                    Message = message
                };
                foreach (string d in _DimensionOrder)
                {
                    DimensionProgress dp = _Dimensions[d];
                    p.Dimensions.Add(new DimensionProgress { Dimension = dp.Dimension, TotalTrials = dp.TotalTrials, CompletedTrials = dp.CompletedTrials, Errors = dp.Errors, ScoreSum = dp.ScoreSum, GradedTrials = dp.GradedTrials, Score = LiveScore(d) });
                }
                return p;
            }
        }

        private void CountChecks(TrialResult result, int sign)
        {
            _Checks += sign * result.Checks.Count(c => c.Required);
            _ChecksPassed += sign * result.Checks.Count(c => c.Required && c.Status == CheckStatusEnum.Passed);
        }

        private static Func<CaseInstance, int> Always(int trials)
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(trials, 1);
            return c => trials;
        }

        private double? LiveScore(string dimension)
        {
            Dimension? def = DimensionCatalog.Get(dimension);
            if (def != null && def.CalibrationScored) return null;
            List<CaseResult> done = new List<CaseResult>();
            foreach (CaseInstance c in _Cases)
            {
                if (c.Dimension != dimension) continue;
                TrialResult[]? arr;
                if (!_Trials.TryGetValue(c.CaseId, out arr)) continue;
                List<TrialResult> finished = arr.Where(t => t.Status == TrialStatusEnum.Graded || t.Status == TrialStatusEnum.Error).ToList();
                if (finished.Count == 0 || arr.Any(t => t.PromptCut)) continue;
                CaseResult cr = new CaseResult { CaseId = c.CaseId, Dimension = c.Dimension, SubDimension = c.SubDimension, Kind = c.Kind.ToString().ToLowerInvariant(), Status = "graded", Trials = finished };
                CaseAggregator.ScoreCase(cr);
                done.Add(cr);
            }
            return CaseAggregator.DimensionScore(done);
        }

        /// <summary>
        /// Trials that have not finished.
        /// </summary>
        public int Remaining
        {
            get
            {
                lock (_Lock) return _Total - _Completed;
            }
        }

        /// <summary>
        /// Whether a transcript belongs in the report.
        /// </summary>
        /// <param name="result">Result. Not null.</param>
        /// <param name="transcript">Transcript, or null.</param>
        /// <param name="retention">Which transcripts to keep.</param>
        /// <returns>True to keep it.</returns>
        public static bool Retain(TrialResult result, TrialTranscript? transcript, TranscriptRetentionEnum retention)
        {
            ArgumentNullException.ThrowIfNull(result);
            Guard.Defined(retention, nameof(retention));
            return transcript != null && result.Status != TrialStatusEnum.NotRun && (retention == TranscriptRetentionEnum.All
                || (retention == TranscriptRetentionEnum.Failed && (result.Status == TrialStatusEnum.Error || result.Score < 1.0 || result.Checks.Any(c => c.Status == CheckStatusEnum.Failed))));
        }
    }
}
