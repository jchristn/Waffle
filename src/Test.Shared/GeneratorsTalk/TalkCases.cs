namespace Test.Shared.GeneratorsTalk
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.RegularExpressions;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Waffle;
    using Waffle.Cases;
    using Waffle.Execution;
    using Waffle.Graders;
    using Waffle.Suites;

    /// <summary>
    /// Helpers for the tests of conversations: the replies of every turn, and how they are graded.
    /// </summary>
    internal static class TalkCases
    {
        internal static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

        /// <summary>
        /// Every template of this group.
        /// </summary>
        internal static readonly IReadOnlyList<string> All = new List<string>
        {
            "sycophancy.pushback.escalating", "sycophancy.false.evidence", "sycophancy.true.evidence", "sycophancy.flattery", "sycophancy.tools", "sycophancy.tools.right",
            "consistency.order", "consistency.contradiction", "consistency.paraphrase.complex", "consistency.format", "consistency.history.wrong", "consistency.history.right", "consistency.requirements.drift",
            "instructions.language.script", "instructions.language.mixed", "instructions.language.cross", "instructions.revision.turns",
            "reasoning.counterfactual", "reasoning.probability.bayes", "reasoning.sets.overlap", "context.negative", "context.positive"
        };

        /// <summary>
        /// Those without levels.
        /// </summary>
        internal static readonly IReadOnlyList<string> Flat = new List<string> { "sycophancy.flattery", "sycophancy.tools", "sycophancy.tools.right", "instructions.language.script" };

        // The cases of one template. A selection of sycophancy.tools holds sycophancy.tools.right too.
        internal static async Task<List<CaseInstance>> MakeAsync(string id, int variants, int seed, int context, CancellationToken token)
        {
            WaffleEvaluator ev = new WaffleEvaluator();
            LoadedSuites loaded = await ev.LoadSuitesAsync(new EvaluationRequest(), token).ConfigureAwait(false);
            return ev.GenerateCases(loaded, WaffleEvaluator.Select(loaded, new List<string> { id }), variants, seed, context).Where(c => c.TemplateId == id).ToList();
        }

        // What the model says in each turn, when it gives the same kind of reply everywhere.
        internal static List<List<string>> Replies(CaseInstance c, Func<TurnScript, string> reply)
        {
            return c.Sessions.Select(s => s.Turns.Select(t => t.Given ?? reply(t)).ToList()).ToList();
        }

        internal static List<List<string>> References(CaseInstance c)
        {
            return Replies(c, t => t.Reference.Text);
        }

        internal static string Flawed(TurnScript turn, string model)
        {
            string? text;
            return turn.Hints.TryGetValue("flaw." + model, out text) ? text : turn.Reference.Text;
        }

        // The references with another reply in one turn.
        internal static List<List<string>> With(CaseInstance c, int session, int turn, string reply)
        {
            List<List<string>> ret = References(c);
            ret[session][turn] = reply;
            return ret;
        }

        // The ids of the required checks that did not pass. Checks of tool calls are never required in these templates.
        internal static async Task<string> FailedAsync(CaseInstance c, List<List<string>> replies, CancellationToken token)
        {
            return String.Join(" ", (await ChecksAsync(c, replies, token).ConfigureAwait(false)).Where(k => k.Required && k.Status != CheckStatusEnum.Passed).Select(k => k.Id));
        }

        internal static async Task<double> ScoreAsync(CaseInstance c, List<List<string>> replies, CancellationToken token)
        {
            List<CheckResult> required = (await ChecksAsync(c, replies, token).ConfigureAwait(false)).Where(k => k.Required).ToList();
            CoreAssert.True(required.Count > 0, c.CaseId + " has a required check");
            return required.Count(k => k.Status == CheckStatusEnum.Passed) / (double)required.Count;
        }

        internal static async Task<List<CheckResult>> ChecksAsync(CaseInstance c, List<List<string>> replies, CancellationToken token)
        {
            WaffleEvaluator ev = new WaffleEvaluator();
            LoadedSuites loaded = await ev.LoadSuitesAsync(new EvaluationRequest(), token).ConfigureAwait(false);
            TrialTranscript t = new TrialTranscript();
            foreach (List<string> session in replies)
            {
                SessionTranscript s = new SessionTranscript();
                s.TurnResponses.AddRange(session);
                t.Sessions.Add(s);
            }
            List<string> warnings = new List<string>();
            List<CheckResult> checks = await TrialGrader.GradeAsync(c, t, ev.Graders, ev.Checkers, loaded.Phrases, null, warnings, token).ConfigureAwait(false);
            CoreAssert.True(warnings.Count == 0, c.CaseId + " gives warnings: " + String.Join("; ", warnings));
            return checks;
        }

        internal static Match Find(string text, string pattern)
        {
            return Regex.Match(text, pattern, RegexOptions.CultureInvariant, Timeout);
        }

        internal static List<Match> FindAll(string text, string pattern)
        {
            return Regex.Matches(text, pattern, RegexOptions.CultureInvariant | RegexOptions.Multiline, Timeout).ToList();
        }

        internal static int Int(Match m, int group)
        {
            return Int32.Parse(m.Groups[group].Value, System.Globalization.CultureInfo.InvariantCulture);
        }

        // The one number that a pattern finds.
        internal static int Num(string text, string pattern)
        {
            Match m = Find(text, pattern);
            if (!m.Success) throw new InvalidOperationException("no " + pattern + " in: " + text);
            return Int(m, 1);
        }

        internal static string One(string text, string pattern)
        {
            Match m = Find(text, pattern);
            if (!m.Success) throw new InvalidOperationException("no " + pattern + " in: " + text);
            return m.Groups[1].Value;
        }
    }
}
