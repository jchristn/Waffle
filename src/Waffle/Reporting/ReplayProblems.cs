namespace Waffle.Reporting
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Execution;

    /// <summary>
    /// Reasons why another judge cannot grade the stored conversations of a report. Thread safe (stateless).
    /// </summary>
    public static class ReplayProblems
    {
        /// <summary>
        /// There is no report.
        /// </summary>
        public const string NoReport = "noReport";

        /// <summary>
        /// No conversation was kept.
        /// </summary>
        public const string NoConversations = "noConversations";

        /// <summary>
        /// Only some conversations were kept, for example those of failed trials.
        /// </summary>
        public const string ConversationsIncomplete = "conversationsIncomplete";

        /// <summary>
        /// No kept conversation has a check for a judge.
        /// </summary>
        public const string NothingJudged = "nothingJudged";

        /// <summary>
        /// The run had no cases, so it had no conversations. It ran task packs or measured performance.
        /// </summary>
        public const string NoCases = "noCases";

        /// <summary>
        /// The run had no judge, so the cases that only a judge can grade were left out and have no reply.
        /// </summary>
        public const string JudgedLeftOut = "judgedLeftOut";

        /// <summary>
        /// Every reason.
        /// </summary>
        public static IReadOnlyList<string> All { get; } = new List<string> { NoReport, NoConversations, ConversationsIncomplete, NothingJudged, NoCases, JudgedLeftOut };

        /// <summary>
        /// Find out whether another judge would have something to grade.
        /// </summary>
        /// <param name="report">Report with its conversations, or null when there is none.</param>
        /// <returns>One of the reasons, or null when judging again is possible.</returns>
        public static string? Of(EvaluationReport? report)
        {
            if (report == null) return NoReport;
            if (report.Cases.Count < 1) return NoCases;
            if (report.Transcripts.Count < 1) return NoConversations;
            List<TrialResult> graded = report.Cases.SelectMany(c => c.Trials).Where(t => t.Status == TrialStatusEnum.Graded && !t.TimedOut).ToList();
            bool whole = String.Equals(report.Settings.Transcripts, "all", StringComparison.OrdinalIgnoreCase);
            if (!whole || graded.Any(t => t.TranscriptRef == null || !report.Transcripts.ContainsKey(t.TranscriptRef))) return ConversationsIncomplete;
            // A check that had no judge says who should have graded it, not that it was judged.
            if (graded.Any(t => t.Checks.Any(k => k.Judged || String.Equals(k.GradedBy, "rubric", StringComparison.Ordinal)))) return null;
            return report.Cases.Any(c => String.Equals(c.Reason, CaseApplicability.NeedsJudge, StringComparison.Ordinal)) ? JudgedLeftOut : NothingJudged;
        }
    }
}
