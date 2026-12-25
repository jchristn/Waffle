namespace Waffle.Server.Core.Runs
{
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Reporting;
    using Waffle.Runner.Protocol;

    /// <summary>
    /// Codes of sentences the server writes about a run and of its events. Codes of report sentences are in
    /// <see cref="ReportMessageCodes"/>.
    /// </summary>
    public static class RunMessageCodes
    {
        /// <summary>No judge is set. No values.</summary>
        public const string NoJudge = "noJudge";

        /// <summary>The subject judges itself. No values.</summary>
        public const string SubjectJudgesItself = "subjectJudgesItself";

        /// <summary>The estimate has no pack tasks. Value <c>tasks</c>.</summary>
        public const string PackTasksLeftOut = "packTasksLeftOut";

        /// <summary>Content storage is full. No values.</summary>
        public const string ContentStorageFull = "contentStorageFull";

        /// <summary>The run started. No values.</summary>
        public const string RunStarted = "runStarted";

        /// <summary>The run continues. No values.</summary>
        public const string RunResumed = "runResumed";

        /// <summary>The run continues and repeats errored trials. Value <c>trials</c>.</summary>
        public const string RunResumedRepeating = "runResumedRepeating";

        /// <summary>No new trials start. No values.</summary>
        public const string PauseRequested = "pauseRequested";

        /// <summary>A request was sent again. Values <c>case</c>, <c>trial</c>, <c>attempt</c>, <c>maxRetries</c>, <c>errorClass</c> and <c>error</c>.</summary>
        public const string RequestRetried = RunnerEventCodes.RequestRetried;

        /// <summary>A trial ended with an error. Values <c>case</c>, <c>trial</c>, <c>errorClass</c> and <c>error</c>.</summary>
        public const string TrialFailed = "trialFailed";

        /// <summary>Further events are not stored. No values.</summary>
        public const string EventsLeftOut = "eventsLeftOut";

        /// <summary>
        /// Event: the runner lost the run, so it starts again from the beginning.
        /// </summary>
        public const string RunnerStartsOver = "runnerStartsOver";

        /// <summary>
        /// Event: what the runner is doing with the run. Parameters `state` and `error`, a note of the runner as text.
        /// </summary>
        public const string RunnerState = "runnerState";

        /// <summary>
        /// Event: the runner ended the run without completing it. Parameters `outcome` and `error`, its reason as text.
        /// </summary>
        public const string RunnerRunEnded = "runnerRunEnded";

        /// <summary>
        /// Event: records were damaged on the runner's disk.
        /// </summary>
        public const string RecordsLost = "recordsLost";

        /// <summary>
        /// Event: the runner left out the performance step of the profile.
        /// </summary>
        public const string PerformanceLeftOut = RunnerEventCodes.PerformanceLeftOut;

        /// <summary>
        /// Event: a task trial could not be kept across a restart of the runner and runs again. Parameters `pack`, `task` and `error`.
        /// </summary>
        public const string PackTrialRepeats = RunnerEventCodes.PackTrialRepeats;

        /// <summary>
        /// Codes of warnings of a plan and a new run that come from the server.
        /// </summary>
        public static IReadOnlyList<string> Plan { get; } = new List<string> { NoJudge, SubjectJudgesItself, PackTasksLeftOut, ContentStorageFull };

        /// <summary>
        /// Codes of run events that come from the server.
        /// </summary>
        public static IReadOnlyList<string> Events { get; } = new List<string> { RunStarted, RunResumed, RunResumedRepeating, PauseRequested, RequestRetried, TrialFailed, EventsLeftOut, RunnerStartsOver, RunnerState, RunnerRunEnded, RecordsLost, PerformanceLeftOut, PackTrialRepeats };

        /// <summary>
        /// Every code of a sentence or event, those of reports first.
        /// </summary>
        public static IReadOnlyList<string> All { get; } = ReportMessageCodes.All.Concat(Plan).Concat(Events).ToList();
    }
}
