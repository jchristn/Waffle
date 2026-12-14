namespace Waffle.Execution
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Cases;
    using Waffle.Exceptions;
    using Waffle.Graders;
    using Waffle.Judging;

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
        public static async Task<List<CheckResult>> GradeAsync(CaseInstance testCase, TrialTranscript transcript, GraderRegistry graders, CheckerRegistry checkers, PhraseBook phrases, IJudge? judge, List<string> warnings, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(testCase);
            ArgumentNullException.ThrowIfNull(transcript);
            List<CheckResult> results = new List<CheckResult>();
            foreach (GraderSpec spec in testCase.Graders)
            {
                token.ThrowIfCancellationRequested();
                IGrader? grader = graders.Find(spec.Type);
                if (grader == null)
                {
                    lock (warnings) warnings.Add(testCase.CaseId + ": unknown grader type '" + spec.Type + "'.");
                    results.AddRange(spec.Checks.Select(c => NotGraded(c, spec.Type, "unknown grader type")));
                    continue;
                }
                GradingContext ctx = new GradingContext { Case = testCase, Spec = spec, Transcript = transcript, Phrases = phrases, Checkers = checkers, Judge = judge };
                try
                {
                    List<CheckResult> r = await grader.GradeAsync(ctx, token).ConfigureAwait(false);
                    results.AddRange(r);
                }
                catch (Exception ex) when (ex is GraderException || ex is JudgeException || ex is KeyNotFoundException || ex is ArgumentException || ex is FormatException || ex is InvalidOperationException)
                {
                    lock (warnings) warnings.Add(testCase.CaseId + ": grader '" + spec.Type + "' failed: " + ex.Message);
                    results.AddRange(spec.Checks.Select(c => NotGraded(c, spec.Type, "grader error: " + ex.Message)));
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
            List<CheckResult> graded = checks.Where(c => c.Required && c.Status != CheckStatusEnum.NotGraded).ToList();
            if (graded.Count < 1) return 0;
            return (double)graded.Count(c => c.Status == CheckStatusEnum.Passed) / graded.Count;
        }

        private static CheckResult NotGraded(CheckSpec spec, string type, string evidence)
        {
            return new CheckResult { Id = spec.Id, Status = CheckStatusEnum.NotGraded, GradedBy = type, Evidence = evidence, Required = spec.Required, Group = spec.Group };
        }
    }
}
