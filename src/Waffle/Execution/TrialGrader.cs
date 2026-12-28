namespace Waffle.Execution
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.Json;
    using System.Text.RegularExpressions;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Cases;
    using Waffle.Exceptions;
    using Waffle.Graders;
    using Waffle.Judging;
    using Waffle.Reporting;
    using Waffle.Telemetry;

    /// <summary>
    /// Runs every grader of a case over a transcript. Thread safe (stateless).
    /// </summary>
    public static class TrialGrader
    {
        /// <summary>
        /// Grade a transcript.
        /// </summary>
        /// <param name="testCase">Case.</param>
        /// <param name="transcript">Transcript.</param>
        /// <param name="graders">Grader registry.</param>
        /// <param name="checkers">Checker registry.</param>
        /// <param name="phrases">Phrase lists.</param>
        /// <param name="judge">Judge or null.</param>
        /// <param name="warnings">Grader failures are appended here; the affected checks are NotGraded.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Check results.</returns>
        public static Task<List<CheckResult>> GradeAsync(CaseInstance testCase, TrialTranscript transcript, GraderRegistry graders, CheckerRegistry checkers, PhraseBook phrases, IJudge? judge, List<string> warnings, CancellationToken token)
        {
            return GradeWithPanelAsync(testCase, transcript, graders, checkers, phrases, new JudgePanel { Judge = judge }, warnings, token);
        }

        /// <summary>
        /// Grade a transcript with a judge panel.
        /// </summary>
        /// <param name="testCase">Case. Not null.</param>
        /// <param name="transcript">Transcript. Not null.</param>
        /// <param name="graders">Graders. Not null.</param>
        /// <param name="checkers">Checkers. Not null.</param>
        /// <param name="phrases">Phrase lists. Not null.</param>
        /// <param name="panel">Judge, votes and policy. Not null.</param>
        /// <param name="warnings">Receives grader problems. Not null.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Check results.</returns>
        public static async Task<List<CheckResult>> GradeWithPanelAsync(CaseInstance testCase, TrialTranscript transcript, GraderRegistry graders, CheckerRegistry checkers, PhraseBook phrases, JudgePanel panel, List<string> warnings, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(testCase);
            ArgumentNullException.ThrowIfNull(transcript);
            ArgumentNullException.ThrowIfNull(graders);
            ArgumentNullException.ThrowIfNull(checkers);
            ArgumentNullException.ThrowIfNull(phrases);
            ArgumentNullException.ThrowIfNull(panel);
            ArgumentNullException.ThrowIfNull(warnings);
            List<CheckResult> results = new List<CheckResult>();
            foreach (GraderSpec spec in testCase.Graders)
            {
                token.ThrowIfCancellationRequested();
                IGrader? grader = graders.Find(spec.Type);
                if (grader == null)
                {
                    lock (warnings) MessageLog.Add(warnings, ReportMessages.GraderUnknown(testCase.CaseId, spec.Type));
                    List<CheckResult> unknown = spec.Checks.Select(c => NotGraded(c, spec.Type, "unknown grader type")).ToList();
                    Record(spec, unknown);
                    results.AddRange(unknown);
                    continue;
                }
                GradingContext ctx = new GradingContext { Case = testCase, Spec = spec, Transcript = transcript, Phrases = phrases, Checkers = checkers, Judge = panel.Judge, Panel = panel };
                using TelemetryGrading recorded = TelemetryScope.Current.BeginGrading(spec);
                try
                {
                    List<CheckResult> r = await grader.GradeAsync(ctx, token).ConfigureAwait(false);
                    recorded.Complete(r, transcript.Sessions.LastOrDefault()?.TurnResponses.LastOrDefault());
                    results.AddRange(r);
                }
                catch (Exception ex) when (ex is GraderException || ex is JudgeException || ex is KeyNotFoundException || ex is ArgumentException || ex is FormatException || ex is InvalidOperationException
                    || ex is RegexMatchTimeoutException || ex is JsonException || ex is ArithmeticException)
                {
                    lock (warnings) MessageLog.Add(warnings, ReportMessages.GraderFailed(testCase.CaseId, spec.Type, ex.Message));
                    List<CheckResult> none = spec.Checks.Select(c => NotGraded(c, spec.Type, "grader error: " + ex.Message)).ToList();
                    recorded.Complete(none);
                    results.AddRange(none);
                }
            }
            return results;
        }

        /// <summary>
        /// Trial score: passed required graded checks over required graded checks; 0 when none could be graded.
        /// </summary>
        /// <param name="checks">Checks.</param>
        /// <returns>Score.</returns>
        public static double Score(List<CheckResult> checks)
        {
            Guard.NoNulls(checks, nameof(checks));
            List<CheckResult> graded = checks.Where(c => c.Required && c.Status != CheckStatusEnum.NotGraded).ToList();
            if (graded.Count < 1) return 0;
            return (double)graded.Count(c => c.Status == CheckStatusEnum.Passed) / graded.Count;
        }

        /// <summary>
        /// The checks of a trial that ran out of time and counts as failed.
        /// </summary>
        /// <param name="testCase">Case. Not null.</param>
        /// <param name="evidence">Evidence for each check. Not null.</param>
        /// <returns>Every check of the case, failed.</returns>
        public static List<CheckResult> FailAll(CaseInstance testCase, string evidence)
        {
            ArgumentNullException.ThrowIfNull(testCase);
            ArgumentNullException.ThrowIfNull(evidence);
            List<CheckResult> ret = new List<CheckResult>();
            foreach (GraderSpec g in testCase.Graders)
            {
                List<CheckResult> failed = g.Checks.Select(c => new CheckResult { Id = c.Id, Status = CheckStatusEnum.Failed, GradedBy = g.Type, Evidence = evidence, Required = c.Required, Group = c.Group }).ToList();
                Record(g, failed);
                ret.AddRange(failed);
            }
            return ret;
        }

        /// <summary>
        /// The checks of a trial that must not be graded.
        /// </summary>
        /// <param name="testCase">Case. Not null.</param>
        /// <param name="evidence">Evidence for each check. Not null.</param>
        /// <returns>Every check of the case, not graded.</returns>
        internal static List<CheckResult> Ungraded(CaseInstance testCase, string evidence)
        {
            ArgumentNullException.ThrowIfNull(testCase);
            ArgumentNullException.ThrowIfNull(evidence);
            List<CheckResult> ret = new List<CheckResult>();
            foreach (GraderSpec g in testCase.Graders)
            {
                List<CheckResult> none = g.Checks.Select(c => NotGraded(c, g.Type, evidence)).ToList();
                Record(g, none);
                ret.AddRange(none);
            }
            return ret;
        }

        private static void Record(GraderSpec spec, List<CheckResult> results)
        {
            using (TelemetryGrading recorded = TelemetryScope.Current.BeginGrading(spec)) recorded.Complete(results);
        }

        private static CheckResult NotGraded(CheckSpec spec, string type, string evidence)
        {
            return new CheckResult { Id = spec.Id, Status = CheckStatusEnum.NotGraded, GradedBy = type, Evidence = evidence, Required = spec.Required, Group = spec.Group };
        }
    }
}
