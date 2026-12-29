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
        /// Incomplete: a limit on tokens, cost or requests was reached. Parameters `tokens`, `maxTokens`, `costUsd`, `maxCostUsd`, `requests` and `maxRequests`, each only when it applies, `scope` (`run` or `behavior`) for a limit of the profile, and `judge` (`included` or `excluded`) when the run has a judge.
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
        /// The changes of a built-in suite were made for another version of it. Parameters `suite`, `from` and `to`.
        /// </summary>
        public const string SuiteChangesVersion = "suiteChangesVersion";

        /// <summary>
        /// Replay: the changes of a built-in suite are gone, so its changed tests keep their grades. Parameter `suite`.
        /// </summary>
        public const string SuiteChangesMissing = "suiteChangesMissing";

        /// <summary>
        /// Warning: other sources add entries to phrase lists that a built-in suite uses, so its replies can be graded differently.
        /// Parameters `suite` and `lists`, the ids of the lists with commas between them.
        /// </summary>
        public const string SuitePhrasesAdded = "suitePhrasesAdded";

        /// <summary>
        /// Replay: the added entries of phrase lists are gone, so the cases of the built-in suite keep their grades. Parameter `suite`.
        /// </summary>
        public const string SuitePhrasesMissing = "suitePhrasesMissing";

        /// <summary>
        /// Warning: stored conversations were graded again. Parameter `runId`.
        /// </summary>
        public const string Replayed = "replayed";

        /// <summary>
        /// Warning of a replay: judged cases of the run have no reply to grade. Parameter `cases`.
        /// </summary>
        public const string ReplayLeftOut = "replayLeftOut";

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
        /// Reason of a performance result: a workload was skipped, because it needs more context than the setting maxContextTokens. Parameters `needed` and `limit`.
        /// </summary>
        public const string WorkloadAboveMaxContext = "workloadAboveMaxContext";

        /// <summary>
        /// Reason of a performance result: a workload was skipped, because it needs more context than the endpoint reports. Parameters `needed`, `limit` and `source`.
        /// </summary>
        public const string WorkloadAboveEndpointContext = "workloadAboveEndpointContext";

        /// <summary>
        /// Reason of a performance result: a workload was skipped, because it needs more simultaneous requests than are allowed. Parameters `needed` and `limit`.
        /// </summary>
        public const string WorkloadAboveConcurrency = "workloadAboveConcurrency";

        /// <summary>
        /// Reason of a performance result: canceled. No parameters.
        /// </summary>
        public const string MeasurementCanceled = "measurementCanceled";

        /// <summary>
        /// Reason of a performance result: a time limit was reached. Parameters `setting` (`stepTimeoutSeconds` or `runTimeoutSeconds`) and `seconds`.
        /// </summary>
        public const string MeasurementTimeLimit = "measurementTimeLimit";

        /// <summary>
        /// Warning of a performance result: the limiter could not keep other work off the host. No parameters.
        /// </summary>
        public const string MeasurementNotAlone = "measurementNotAlone";

        /// <summary>
        /// Warning of a performance result: requests waited for other work on the same host. Parameters `waitMs` and
        /// `workloads`, the number of workloads whose rates are missing for that reason.
        /// </summary>
        public const string MeasurementShared = "measurementShared";

        /// <summary>
        /// Reason of a performance result: the first iterations all failed. Parameters `failures` and `error`.
        /// </summary>
        public const string MeasurementNothingSucceeded = "measurementNothingSucceeded";

        /// <summary>
        /// Reason of a performance result: the endpoint cannot be reached at all. Parameters `attempts` and `error`.
        /// </summary>
        public const string EndpointNotReached = "endpointNotReached";

        /// <summary>
        /// Reason of a performance result: a workload stopped, because too many iterations failed in a row. Parameters `failures` and `error`.
        /// </summary>
        public const string WorkloadFailuresInARow = "workloadFailuresInARow";

        /// <summary>
        /// Reason of a performance result: not every iteration of a workload ran. No parameters.
        /// </summary>
        public const string WorkloadIterationsMissing = "workloadIterationsMissing";

        /// <summary>
        /// Reason of a performance result: no request succeeded. No parameters.
        /// </summary>
        public const string WorkloadNoSuccess = "workloadNoSuccess";

        /// <summary>
        /// Reason of a performance result: every workload was skipped. No parameters.
        /// </summary>
        public const string WorkloadsAllSkipped = "workloadsAllSkipped";

        /// <summary>
        /// Reason of a performance result: there are no timeouts to suggest, because no measured request succeeded. No parameters.
        /// </summary>
        public const string TimeoutsNoSuccess = "timeoutsNoSuccess";

        /// <summary>
        /// Warning of a performance result: some requests timed out and are not part of the suggested timeouts. No parameters.
        /// </summary>
        public const string TimeoutsMaybeShort = "timeoutsMaybeShort";

        /// <summary>
        /// Reason of a performance result: Waffle cannot ask this kind of subject for its context size. Parameter `provider`,
        /// or the way the subject is reached when it has no provider.
        /// </summary>
        public const string ContextNotSupported = "contextNotSupported";

        /// <summary>
        /// Reason of a performance result: the endpoint answers, but does not report a context size. Parameter `model`, empty when it is not known.
        /// </summary>
        public const string ContextNotReported = "contextNotReported";

        /// <summary>
        /// Reason of a performance result: the endpoint could not be reached to ask for its context size. Parameter `error`.
        /// </summary>
        public const string ContextNotReached = "contextNotReached";

        /// <summary>
        /// Reason of a performance result: the endpoint did not answer the question for its context size in time. Parameter `seconds`.
        /// </summary>
        public const string ContextNoAnswer = "contextNoAnswer";

        /// <summary>
        /// Warning of a performance result: the endpoint reports less context than the setting maxContextTokens. Parameters `reported` and `configured`.
        /// </summary>
        public const string ContextReportedSmaller = "contextReportedSmaller";

        /// <summary>
        /// Warning of a performance result: there are no first-output times, because streaming was turned off. No parameters.
        /// </summary>
        public const string FirstOutputStreamingOff = "firstOutputStreamingOff";

        /// <summary>
        /// Warning of a performance result: there are no first-output times, because the endpoint refused streaming or did not stream. No parameters.
        /// </summary>
        public const string FirstOutputNotStreamed = "firstOutputNotStreamed";

        /// <summary>
        /// Warning of a performance result: there are no first-output times, because the subject does not measure them or sent no output. No parameters.
        /// </summary>
        public const string FirstOutputNotMeasured = "firstOutputNotMeasured";

        /// <summary>
        /// Warning of a performance result: the endpoint did not report every number of output tokens, so some rates rest on estimates. No parameters.
        /// </summary>
        public const string OutputTokensEstimated = "outputTokensEstimated";

        /// <summary>
        /// Warning of a performance result: the endpoint counted clearly more or fewer input tokens than a workload aimed for. Parameters `workload`, `target` and `counted`.
        /// </summary>
        public const string InputSizeDiffers = "inputSizeDiffers";

        /// <summary>
        /// Warning: the sampling seed is not sent to a model, because its subject does not support one. Parameter `model`.
        /// </summary>
        public const string SamplingSeedUnsupported = "samplingSeedUnsupported";

        /// <summary>
        /// Warning: a cost limit counts the judge, and the judge has no prices, so its cost is not counted. Parameter `model`.
        /// </summary>
        public const string JudgeUnpriced = "judgeUnpriced";

        /// <summary>
        /// Warning: most answers of the subject were empty. Parameters `empty` and `answers`.
        /// </summary>
        public const string EmptyAnswers = "emptyAnswers";

        /// <summary>
        /// Warning of a plan: the estimate is near or above a limit. Parameters as in <see cref="BudgetReached"/>, with the estimate
        /// as the use.
        /// </summary>
        public const string BudgetTight = "budgetTight";

        /// <summary>
        /// Comparison: some cases are only in one report. Parameter `cases`.
        /// </summary>
        public const string CompareUnmatched = "compareUnmatched";

        /// <summary>
        /// Comparison: the reports have different seeds. Parameters `baseline` and `candidate`.
        /// </summary>
        public const string CompareSeeds = "compareSeeds";

        /// <summary>
        /// Comparison: some dimensions have so few matched cases that no change could be significant. Parameters `few`, `dimensions` and `needed`.
        /// </summary>
        public const string CompareTooFewCases = "compareTooFewCases";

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
        /// Cases were not sent because they do not fit the context window of the endpoint. Parameters `cases`, `window` and `source`.
        /// </summary>
        public const string CasesAboveWindow = "casesAboveWindow";

        /// <summary>
        /// The endpoint read only a part of the prompt of some cases, which are not graded. Parameter `cases`.
        /// </summary>
        public const string PromptsCut = "promptsCut";

        /// <summary>
        /// Every code.
        /// </summary>
        public static IReadOnlyList<string> All { get; } = new List<string>
        {
            Canceled, RunTimeLimit, StepTimeLimit, BudgetReached, SameError, ErrorRate,
            Strong, Weak, WeakFrom, ToolsUnsupported, NothingApplicable, NothingEnabled,
            TrialsRepeated, JudgeFailed, TokensEstimated, SuiteMissing, SuiteChanged, Replayed, ReplayLeftOut,
            SubDimensionShort, DimensionShort, DimensionEmpty, JudgesMissing, SamplingUnsupported, JournalFailed,
            GraderUnknown, GraderFailed, StepNotEnabled, StepNotGiven, StepLeftOut, StepSkipped, StepStopped, StepFailed, StepIncomplete, TelemetryIncomplete, EmptyAnswers, BudgetTight,
            MeasurementCanceled, MeasurementTimeLimit, MeasurementNotAlone, MeasurementShared, MeasurementNothingSucceeded, EndpointNotReached, WorkloadAboveMaxContext, WorkloadAboveEndpointContext, WorkloadAboveConcurrency,
            WorkloadFailuresInARow, WorkloadIterationsMissing, WorkloadNoSuccess, WorkloadsAllSkipped,
            TimeoutsNoSuccess, TimeoutsMaybeShort, ContextNotSupported, ContextNotReported, ContextNotReached, ContextNoAnswer, ContextReportedSmaller,
            FirstOutputStreamingOff, FirstOutputNotStreamed, FirstOutputNotMeasured, OutputTokensEstimated, InputSizeDiffers, SamplingSeedUnsupported, JudgeUnpriced,
            CompareUnmatched, CompareSeeds, CompareTooFewCases, CompareSettings, CompareSuiteVersion, CompareSuiteContent,
            CasesAboveWindow, PromptsCut, SuiteChangesVersion, SuiteChangesMissing, SuitePhrasesAdded, SuitePhrasesMissing
        };
    }
}
