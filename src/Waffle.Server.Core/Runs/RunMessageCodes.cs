namespace Waffle.Server.Core.Runs
{
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Reporting;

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
        public const string RequestRetried = "requestRetried";

        /// <summary>A trial ended with an error. Values <c>case</c>, <c>trial</c>, <c>errorClass</c> and <c>error</c>.</summary>
        public const string TrialFailed = "trialFailed";

        /// <summary>Further events are not stored. No values.</summary>
        public const string EventsLeftOut = "eventsLeftOut";

        /// <summary>
        /// Codes of warnings of a plan and a new run that come from the server.
        /// </summary>
        public static IReadOnlyList<string> Plan { get; } = new List<string> { NoJudge, SubjectJudgesItself, PackTasksLeftOut, ContentStorageFull };

        /// <summary>
        /// Codes of run events that come from the server.
        /// </summary>
        public static IReadOnlyList<string> Events { get; } = new List<string> { RunStarted, RunResumed, RunResumedRepeating, PauseRequested, RequestRetried, TrialFailed, EventsLeftOut };

        /// <summary>
        /// Every code of a sentence or event, those of reports first.
        /// </summary>
        public static IReadOnlyList<string> All { get; } = ReportMessageCodes.All.Concat(Plan).Concat(Events).ToList();
    }
}
