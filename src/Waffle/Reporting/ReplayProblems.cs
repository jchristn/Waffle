namespace Waffle.Reporting
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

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
        /// No kept conversation has a check for a judge. Cases that only a judge can grade are not sent when a run has none.
        /// </summary>
        public const string NothingJudged = "nothingJudged";

        /// <summary>
        /// Every reason.
        /// </summary>
        public static IReadOnlyList<string> All { get; } = new List<string> { NoReport, NoConversations, ConversationsIncomplete, NothingJudged };

        /// <summary>
        /// Find out whether another judge would have something to grade.
        /// </summary>
        /// <param name="report">Report with its conversations, or null when there is none.</param>
        /// <returns>One of the reasons, or null when judging again is possible.</returns>
        public static string? Of(EvaluationReport? report)
        {
            if (report == null) return NoReport;
            if (report.Transcripts.Count < 1) return NoConversations;
            List<TrialResult> graded = report.Cases.SelectMany(c => c.Trials).Where(t => t.Status == TrialStatusEnum.Graded && !t.TimedOut).ToList();
            bool whole = String.Equals(report.Settings.Transcripts, "all", StringComparison.OrdinalIgnoreCase);
            if (!whole || graded.Any(t => t.TranscriptRef == null || !report.Transcripts.ContainsKey(t.TranscriptRef))) return ConversationsIncomplete;
            // A check that had no judge says who should have graded it, not that it was judged.
            return graded.Any(t => t.Checks.Any(k => k.Judged || String.Equals(k.GradedBy, "rubric", StringComparison.Ordinal))) ? null : NothingJudged;
        }
    }
}
