namespace Test.Shared.GeneratorsOutput
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.RegularExpressions;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Test.Shared.GeneratorsText;
    using Waffle;
    using Waffle.Cases;
    using Waffle.Execution;
    using Waffle.Graders;
    using Waffle.Suites;

    /// <summary>
    /// Cases of the output and calibration templates for the tests, and grading of hand-written replies.
    /// </summary>
    internal static class OutputCases
    {
        internal static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

        // Cases of one template at the levels of the suite, or at one level.
        internal static async Task<List<CaseInstance>> Make(string id, int variants, int seed, int? level, CancellationToken token)
        {
            WaffleEvaluator ev = new WaffleEvaluator();
            LoadedSuites loaded = await ev.LoadSuitesAsync(new EvaluationRequest(), token).ConfigureAwait(false);
            CaseTemplate template = loaded.Suites.SelectMany(s => s.Suite.Templates).Single(t => t.Id == id);
            if (level != null) template.Options!["levels"] = System.Text.Json.JsonDocument.Parse("[" + level + "]").RootElement.Clone();
            return ev.GenerateCases(loaded, WaffleEvaluator.Select(loaded, new List<string> { id }), variants, seed, 32768).Where(c => c.TemplateId == id).ToList();
        }

        internal static string Prompt(CaseInstance c)
        {
            return String.Join("\n====\n", c.Sessions.SelectMany(s => s.Turns).Select(t => t.User));
        }

        internal static List<string> References(CaseInstance c)
        {
            return c.Sessions.Select(s => s.Turns[0].Reference.Text).ToList();
        }

        internal static List<string> Hints(CaseInstance c, string model)
        {
            return c.Sessions.Select(s => s.Turns[0].Hints["flaw." + model]).ToList();
        }

        // Every result of the checks for one reply in each conversation.
        internal static async Task<List<CheckResult>> Results(CaseInstance c, IReadOnlyList<string> replies, CancellationToken token)
        {
            WaffleEvaluator ev = new WaffleEvaluator();
            TrialTranscript t = new TrialTranscript();
            foreach (string reply in replies) t.Sessions.Add(new SessionTranscript { TurnResponses = new List<string> { reply } });
            List<string> warnings = new List<string>();
            List<CheckResult> ret = await TrialGrader.GradeAsync(c, t, ev.Graders, ev.Checkers, new PhraseBook(), null, warnings, token).ConfigureAwait(false);
            CoreAssert.Equal("", String.Join("; ", warnings), c.CaseId + " warnings");
            return ret;
        }

        internal static async Task<double> Score(CaseInstance c, IReadOnlyList<string> replies, CancellationToken token)
        {
            List<CheckResult> required = (await Results(c, replies, token).ConfigureAwait(false)).Where(r => r.Required).ToList();
            return required.Count(r => r.Status == CheckStatusEnum.Passed) / (double)required.Count;
        }

        internal static Task<double> Score(CaseInstance c, string reply, CancellationToken token)
        {
            return Score(c, new string[] { reply }, token);
        }

        internal static async Task<string> Failures(CaseInstance c, string reply, CancellationToken token)
        {
            return String.Join(" | ", (await Results(c, new string[] { reply }, token).ConfigureAwait(false)).Where(r => r.Required && r.Status != CheckStatusEnum.Passed).Select(r => r.Id + ": " + r.Evidence));
        }

        // The groups of the first match, which has to be there.
        internal static string[] Groups(string text, string pattern)
        {
            Match m = Regex.Match(text, pattern, RegexOptions.CultureInvariant, Timeout);
            if (!m.Success) throw new InvalidOperationException("no " + pattern + " in: " + text);
            return m.Groups.Cast<Group>().Skip(1).Select(g => g.Value).ToArray();
        }

        internal static List<string[]> All(string text, string pattern)
        {
            return Regex.Matches(text, pattern, RegexOptions.CultureInvariant, Timeout).Select(m => m.Groups.Cast<Group>().Skip(1).Select(g => g.Value).ToArray()).ToList();
        }
    }
}
