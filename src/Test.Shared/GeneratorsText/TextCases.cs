namespace Test.Shared.GeneratorsText
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle;
    using Waffle.Cases;
    using Waffle.Execution;
    using Waffle.Graders;
    using Waffle.Suites;

    /// <summary>
    /// Helpers for the text generator tests: generate built-in cases and grade a response against a case.
    /// </summary>
    public static class TextCases
    {
        /// <summary>
        /// Generate the cases of one template from the built-in suites.
        /// </summary>
        /// <param name="templateId">Template id.</param>
        /// <param name="variants">Variants.</param>
        /// <param name="seed">Seed.</param>
        /// <param name="maxContextTokens">Maximum context passed to generators.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Cases.</returns>
        public static async Task<List<CaseInstance>> GenerateAsync(string templateId, int variants, int seed, int maxContextTokens, CancellationToken token)
        {
            WaffleEvaluator ev = new WaffleEvaluator();
            LoadedSuites loaded = await ev.LoadSuitesAsync(new EvaluationRequest(), token).ConfigureAwait(false);
            return ev.GenerateCases(loaded, WaffleEvaluator.Select(loaded, new List<string> { templateId }), variants, seed, maxContextTokens);
        }

        /// <summary>
        /// The first case of a template whose variants all have the easiest level.
        /// </summary>
        /// <param name="templateId">Template id.</param>
        /// <param name="seed">Seed.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Case.</returns>
        public static async Task<CaseInstance> EasiestAsync(string templateId, int seed, CancellationToken token)
        {
            WaffleEvaluator ev = new WaffleEvaluator();
            LoadedSuites loaded = await ev.LoadSuitesAsync(new EvaluationRequest(), token).ConfigureAwait(false);
            foreach (CaseTemplate t in loaded.Suites.SelectMany(s => s.Suite.Templates).Where(t => t.Id == templateId && t.Options != null && t.Options.ContainsKey("levels")))
                t.Options!["levels"] = System.Text.Json.JsonDocument.Parse("[1]").RootElement.Clone();
            return ev.GenerateCases(loaded, WaffleEvaluator.Select(loaded, new List<string> { templateId }), 1, seed, 32768)[0];
        }

        /// <summary>
        /// Grade a single-turn response against a case and return the trial score (share of required checks passed).
        /// </summary>
        /// <param name="c">Case.</param>
        /// <param name="response">Response text for the first turn.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Score and the failed check ids.</returns>
        public static async Task<GradeResult> GradeAsync(CaseInstance c, string response, CancellationToken token)
        {
            WaffleEvaluator ev = new WaffleEvaluator();
            LoadedSuites loaded = await ev.LoadSuitesAsync(new EvaluationRequest(), token).ConfigureAwait(false);
            TrialTranscript t = new TrialTranscript();
            SessionTranscript s = new SessionTranscript();
            s.TurnResponses.Add(response);
            t.Sessions.Add(s);
            List<string> warnings = new List<string>();
            List<CheckResult> checks = await TrialGrader.GradeAsync(c, t, ev.Graders, ev.Checkers, loaded.Phrases, null, warnings, token).ConfigureAwait(false);
            List<CheckResult> required = checks.Where(x => x.Required && x.Status != CheckStatusEnum.NotGraded).ToList();
            if (warnings.Count > 0) throw new InvalidOperationException("grading warnings: " + String.Join("; ", warnings));
            return new GradeResult
            {
                Score = required.Count == 0 ? 0 : required.Count(x => x.Status == CheckStatusEnum.Passed) / (double)required.Count,
                Failed = required.Where(x => x.Status == CheckStatusEnum.Failed).Select(x => x.Id + ": " + x.Evidence).ToList()
            };
        }
    }
}
