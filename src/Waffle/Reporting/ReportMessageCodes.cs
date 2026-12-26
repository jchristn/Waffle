namespace Waffle.Reporting
{
    using System.Collections.Generic;

    /// <summary>
    /// Codes of <see cref="ReportMessage"/>. A code never changes its meaning; new ones may come with any version.
    /// </summary>
    public static class ReportMessageCodes
    {
        /// <summary>
        /// Incomplete: the run was canceled before every trial ran. No parameters.
        /// </summary>
        public const string Canceled = "canceled";

        /// <summary>
        /// Incomplete: the run reached its time limit. Parameters `seconds` and `left`, the trials that did not run.
        /// </summary>
        public const string RunTimeLimit = "runTimeLimit";

        /// <summary>
        /// Incomplete: the behavior step reached its time limit. Parameters `seconds` and `left`.
        /// </summary>
        public const string StepTimeLimit = "stepTimeLimit";

        /// <summary>
        /// Incomplete: a limit on tokens, cost or requests was reached. Parameters `tokens`, `maxTokens`, `costUsd`, `maxCostUsd`, `requests` and `maxRequests`, each only when it applies, and `scope` (`run` or `behavior`) for a limit of the profile.
        /// </summary>
        public const string BudgetReached = "budgetReached";

        /// <summary>
        /// Incomplete: the first trials all failed the same way. Parameters `trials` and `error`.
        /// </summary>
        public const string SameError = "sameError";

        /// <summary>
        /// Incomplete: too many trials ended with an error. Parameters `errors`, `trials`, `percent` and `allowedPercent`.
        /// </summary>
        public const string ErrorRate = "errorRate";

        /// <summary>
        /// Strength. Parameters `id` (dimension or sub-dimension), `compliant`, `cases` and `confidence`.
        /// </summary>
        public const string Strong = "strong";

        /// <summary>
        /// Weakness. Parameters `id`, `score`, `compliant`, `cases` and `confidence`.
        /// </summary>
        public const string Weak = "weak";

        /// <summary>
        /// Weakness that starts at a load. Parameters `id`, `parameter`, `value`, `compliant`, `trials` and `threshold`.
        /// </summary>
        public const string WeakFrom = "weakFrom";

        /// <summary>
        /// Warning: the model has no tool calling. Parameter `cases`, the cases left out.
        /// </summary>
        public const string ToolsUnsupported = "toolsUnsupported";

        /// <summary>
        /// Warning: no selected case applies to the subject. No parameters.
        /// </summary>
        public const string NothingApplicable = "nothingApplicable";

        /// <summary>
        /// Warning: the profile turns every selected template off. No parameters.
        /// </summary>
        public const string NothingEnabled = "nothingEnabled";

        /// <summary>
        /// Warning: errored trials ran again. Parameter `trials`.
        /// </summary>
        public const string TrialsRepeated = "trialsRepeated";

        /// <summary>
        /// Warning: the judge failed. Parameters `failed`, `judged` and `error`.
        /// </summary>
        public const string JudgeFailed = "judgeFailed";

        /// <summary>
        /// Warning: the subject reports no usage, so token counts are estimates. No parameters.
        /// </summary>
        public const string TokensEstimated = "tokensEstimated";

        /// <summary>
        /// Warning of a replay: a suite is gone. Parameter `suite`.
        /// </summary>
        public const string SuiteMissing = "suiteMissing";

        /// <summary>
        /// Warning of a replay: a suite is not the one of the run. Parameters `suite`, `from` and `to`, its versions.
        /// </summary>
        public const string SuiteChanged = "suiteChanged";

        /// <summary>
        /// Warning: stored conversations were graded again. Parameter `runId`.
        /// </summary>
        public const string Replayed = "replayed";

        /// <summary>
        /// Warning: too few distinct cases. Parameters `subDimension`, `cases` and `target`.
        /// </summary>
        public const string SubDimensionShort = "subDimensionShort";

        /// <summary>
        /// Warning: too few distinct cases. Parameters `dimension`, `cases` and `target`.
        /// </summary>
        public const string DimensionShort = "dimensionShort";

        /// <summary>
        /// Warning: no case applies with these settings. Parameter `dimension`.
        /// </summary>
        public const string DimensionEmpty = "dimensionEmpty";

        /// <summary>
        /// Warning of a plan: judges the profile names are not there. Parameter `judges`.
        /// </summary>
        public const string JudgesMissing = "judgesMissing";

        /// <summary>
        /// Warning: the model takes no temperature or top-p. Parameters `model` and `settings`.
        /// </summary>
        public const string SamplingUnsupported = "samplingUnsupported";

        /// <summary>
        /// Warning: the run cannot be resumed. Parameter `error`.
        /// </summary>
        public const string JournalFailed = "journalFailed";

        /// <summary>
        /// Warning: a suite names a grader that does not exist. Parameters `case` and `grader`.
        /// </summary>
        public const string GraderUnknown = "graderUnknown";

        /// <summary>
        /// Warning: a grader failed. Parameters `case`, `grader` and `error`.
        /// </summary>
        public const string GraderFailed = "graderFailed";

        /// <summary>
        /// Warning: a step has its input, but the profile does not turn it on.
        /// </summary>
        public const string StepNotEnabled = "stepNotEnabled";

        /// <summary>
        /// Warning: the profile turns a step on that has no input.
        /// </summary>
        public const string StepNotGiven = "stepNotGiven";

        /// <summary>
        /// Warning: the host left a step out, and says why.
        /// </summary>
        public const string StepLeftOut = "stepLeftOut";

        /// <summary>
        /// Warning: a step did not run because the run had stopped.
        /// </summary>
        public const string StepSkipped = "stepSkipped";

        /// <summary>
        /// Warning: a step was stopped before it ended.
        /// </summary>
        public const string StepStopped = "stepStopped";

        /// <summary>
        /// Warning: a step failed.
        /// </summary>
        public const string StepFailed = "stepFailed";

        /// <summary>
        /// Warning: a step has results, but not all of them. Parameters `step` and `error`.
        /// </summary>
        public const string StepIncomplete = "stepIncomplete";

        /// <summary>
        /// Warning: telemetry was lost.
        /// </summary>
        public const string TelemetryIncomplete = "telemetryIncomplete";

        /// <summary>
        /// Comparison: some cases are only in one report. Parameter `cases`.
        /// </summary>
        public const string CompareUnmatched = "compareUnmatched";

        /// <summary>
        /// Comparison: the reports have different seeds. Parameters `baseline` and `candidate`.
        /// </summary>
        public const string CompareSeeds = "compareSeeds";

        /// <summary>
        /// Comparison: settings that can change scores differ. Parameters `kind` (`sampling`, `tool`, `judging` or `streaming`) and `settings`, each as `name: baseline / candidate`.
        /// </summary>
        public const string CompareSettings = "compareSettings";

        /// <summary>
        /// Comparison: a suite has another version. Parameters `suite`, `baseline` and `candidate`.
        /// </summary>
        public const string CompareSuiteVersion = "compareSuiteVersion";

        /// <summary>
        /// Comparison: a suite has other content under the same version. Parameter `suite`.
        /// </summary>
        public const string CompareSuiteContent = "compareSuiteContent";

        /// <summary>
        /// Every code.
        /// </summary>
        public static IReadOnlyList<string> All { get; } = new List<string>
        {
            Canceled, RunTimeLimit, StepTimeLimit, BudgetReached, SameError, ErrorRate,
            Strong, Weak, WeakFrom, ToolsUnsupported, NothingApplicable, NothingEnabled,
            TrialsRepeated, JudgeFailed, TokensEstimated, SuiteMissing, SuiteChanged, Replayed,
            SubDimensionShort, DimensionShort, DimensionEmpty, JudgesMissing, SamplingUnsupported, JournalFailed,
            GraderUnknown, GraderFailed, StepNotEnabled, StepNotGiven, StepLeftOut, StepSkipped, StepStopped, StepFailed, StepIncomplete, TelemetryIncomplete,
            CompareUnmatched, CompareSeeds, CompareSettings, CompareSuiteVersion, CompareSuiteContent
        };
    }
}
