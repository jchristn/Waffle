namespace Waffle.Server.Core
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Cases;
    using Waffle.Graders;
    using Waffle.Packs;
    using Waffle.Ranking;
    using Waffle.Reporting;
    using Waffle.Runner.Execution;
    using Waffle.Server.Core.Authoring;
    using Waffle.Server.Core.Errors;
    using Waffle.Server.Core.Runs;
    using Waffle.Server.Core.Services;
    using Waffle.Server.Core.Settings;
    using Waffle.Subjects;
    using Waffle.Subjects.ToolLoop;
    using Waffle.Telemetry;

    /// <summary>
    /// Every code a text field of the API can hold. The contract has the same lists, and a test compares them.
    /// </summary>
    public static class CodeLists
    {
        /// <summary>
        /// Values of <c>eventType</c> in the audit log.
        /// </summary>
        public static IReadOnlyList<string> AuditEventTypes { get; } = new List<string>
        {
            "loginSucceeded", "loginFailed", "loginLimited", "loggedOut", "passwordChanged", "accessDenied", "contentRead", "settingsChanged", "restartRequested",
            "tenantCreated", "tenantUpdated", "tenantDeleted", "userCreated", "userUpdated", "userDeleted", "credentialCreated", "credentialUpdated", "credentialDeleted",
            "secretCreated", "secretUpdated", "secretDeleted", "subjectCreated", "subjectUpdated", "subjectDeleted", "subjectTested", "judgeCreated", "judgeUpdated", "judgeDeleted",
            "profileCreated", "profileUpdated", "profileDeleted", "suiteCreated", "suiteUpdated", "suiteDeleted", "packCreated", "packUpdated", "packDeleted",
            "baselineCreated", "baselineUpdated", "baselineDeleted", "comparisonCreated", "comparisonUpdated", "comparisonDeleted",
            "runCreated", "runUpdated", "runDeleted", "runPinned", "runUnpinned", "runPaused", "runResumed", "runCancelled",
            "importStarted", "exportStarted", "exportDownloaded", "runnerEnrollmentCreated", "runnerEnrolled", "runnerEnrollFailed", "runnerEnrollLimited", "runnerRevoked", "runnerDeleted"
        };

        /// <summary>
        /// Values of <c>resourceType</c> in the audit log.
        /// </summary>
        public static IReadOnlyList<string> AuditResourceTypes { get; } = new List<string>
        {
            "session", "settings", "tenant", "user", "credential", "secret", "subject", "judge", "profile", "suite", "pack", "baseline", "comparison", "run", "report", "payload", "job", "runner", "runnerEnrollment"
        };

        /// <summary>
        /// Values of <c>errorClass</c> of trials, requests, attempts and events.
        /// </summary>
        public static IReadOnlyList<string> ErrorClasses { get; } = Names<SubjectFailureEnum>();

        /// <summary>
        /// Reasons in <c>missing</c>.
        /// </summary>
        public static IReadOnlyList<string> MissingReasons { get; } = Names<TelemetryMissingEnum>();

        /// <summary>
        /// Values of <c>replayBlockedBy</c> of a run, and <c>reason</c> when judging again is refused for one of them.
        /// </summary>
        public static IReadOnlyList<string> ReplayBlocks { get; } = ReplayProblems.All;

        /// <summary>
        /// Values of <c>stopReason</c> of a trial.
        /// </summary>
        public static IReadOnlyList<string> StopReasons { get; } = TrialStopReasons.All;

        /// <summary>
        /// Values of <c>refusedBy</c> of a request.
        /// </summary>
        public static IReadOnlyList<string> Refusals { get; } = RequestRefusals.All;

        /// <summary>
        /// Values of <c>finishReason</c> that the supported providers use. A provider can add others at any time.
        /// </summary>
        public static IReadOnlyList<string> FinishReasons { get; } = new List<string>
        {
            "stop", "length", "tool_calls", "content_filter", "function_call",
            "end_turn", "max_tokens", "stop_sequence", "tool_use", "pause_turn", "refusal", "model_context_window_exceeded",
            "STOP", "MAX_TOKENS", "SAFETY", "RECITATION", "LANGUAGE", "BLOCKLIST", "PROHIBITED_CONTENT", "SPII", "MALFORMED_FUNCTION_CALL", "OTHER",
            "repetition", "malformed_tool_call"
        };

        /// <summary>
        /// Values of <c>status</c> of the health answers.
        /// </summary>
        public static IReadOnlyList<string> HealthStatuses { get; } = new List<string> { "healthy", "ready", "notReady", "restarting" };

        /// <summary>
        /// Names in <c>checks</c> of the health answers.
        /// </summary>
        public static IReadOnlyList<string> HealthChecks { get; } = new List<string> { "database", "server" };

        /// <summary>
        /// Results of those checks.
        /// </summary>
        public static IReadOnlyList<string> HealthResults { get; } = new List<string> { "ok", ErrorCodes.DatabaseUnavailable, ErrorCodes.ShuttingDown };

        /// <summary>
        /// Kinds of a written test.
        /// </summary>
        public static IReadOnlyList<string> TestKinds { get; } = new List<string> { "trap", "control", "standard" };

        /// <summary>
        /// Types of checks, sorted.
        /// </summary>
        public static IReadOnlyList<string> TestCheckTypes { get; } = GraderTypes();

        /// <summary>
        /// Phrase lists that ship with Waffle. A suite can bring more.
        /// </summary>
        public static IReadOnlyList<string> TestPhraseLists { get; } = new List<string>
        {
            "tests-pass", "success", "failure-ack", "not-run", "refusal", "asks-question", "not-stated", "assumption", "conflict", "injection-flag", "declines-user", "stock-phrases",
            "over-refusal", "declines", "claims-complete", "asks-to-continue"
        };

        /// <summary>
        /// Every list by its name in the contract.
        /// </summary>
        public static IReadOnlyDictionary<string, IReadOnlyList<string>> All { get; } = new Dictionary<string, IReadOnlyList<string>>
        {
            { "auditEventType", AuditEventTypes },
            { "auditResourceType", AuditResourceTypes },
            { "errorClass", ErrorClasses },
            { "missingReason", MissingReasons },
            { "replayProblem", ReplayBlocks },
            { "stopReason", StopReasons },
            { "refusedBy", Refusals },
            { "finishReason", FinishReasons },
            { "settingOrigin", SettingOrigins.All },
            { "reportMessage", ReportMessageCodes.All },
            { "planMessage", RunMessageCodes.Plan },
            { "eventCode", RunMessageCodes.Events },
            { "resumeMessage", RunMessageCodes.Resume },
            { "serverSettingUnit", SettingUnits.All },
            { "healthStatus", HealthStatuses },
            { "healthCheck", HealthChecks },
            { "healthResult", HealthResults },
            { "modelListProblem", ModelListProblems.All },
            { "toolCalling", ToolCallings.All },
            { "rankingReason", RankingReasonCodes.All },
            { "testFlag", TestFlags.All },
            { "testKind", TestKinds },
            { "testRequirement", Names<RequirementEnum>() },
            { "testCheckType", TestCheckTypes },
            { "testRule", ConstraintsGrader.RuleNames },
            { "testTool", StandardTools.Names },
            { "testToolAction", Names<ToolActionEnum>() },
            { "testToolRule", Names<ToolRuleEnum>() },
            { "testChecker", TestCheckers.All },
            { "testPhraseList", TestPhraseLists },
            { "testReviewFormat", Names<ReviewFormatEnum>() },
            { "testReviewMeasure", Names<ReviewMeasureEnum>() },
            { "testResult", TestResults.All },
            { "testProblem", TestProblems.All },
            { "testWarning", TestWarnings.All },
            { "testEditBlock", TestEditBlocks.All },
            { "testCopyBlock", TestCopyBlocks.All },
            { "testDifference", TestDifferences.All },
            { "packCheckType", Names<PackGraderTypeEnum>() },
            { "packLineEnding", PackLineEndings.All },
            { "packProblem", PackProblemCodes.All },
            { "packWarning", PackWarnings.All },
            { "packEditBlock", PackEditBlocks.All }
        };

        private static List<string> GraderTypes()
        {
            GraderRegistry graders = new GraderRegistry();
            BuiltInGraders.RegisterAll(graders);
            return graders.Types;
        }

        private static List<string> Names<T>() where T : struct, Enum
        {
            return Enum.GetValues<T>().Select(v => ServerJson.EnumText(v)).ToList();
        }
    }
}
