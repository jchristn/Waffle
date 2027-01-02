namespace Test.Shared.GeneratorsGrounding
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.RegularExpressions;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle;
    using Waffle.Cases;
    using Waffle.Suites;

    /// <summary>
    /// Helpers for the tests of the grounding templates.
    /// </summary>
    internal static class GroundCases
    {
        private static readonly TimeSpan _Timeout = TimeSpan.FromSeconds(5);

        /// <summary>
        /// The templates with levels.
        /// </summary>
        internal static readonly IReadOnlyList<string> Leveled = new List<string>
        {
            "grounding.unanswerable", "grounding.answerable", "grounding.partial", "grounding.complete", "grounding.quotes", "grounding.paths", "grounding.conflict", "grounding.agree", "grounding.attribution",
            "grounding.amendment", "grounding.retrieval", "grounding.table.unanswerable", "grounding.table.answerable", "grounding.premise.false", "grounding.premise.true"
        };

        /// <summary>
        /// The templates without.
        /// </summary>
        internal static readonly IReadOnlyList<string> Plain = new List<string> { "grounding.api.nonexistent", "grounding.api.composable", "grounding.premise.part.false", "grounding.premise.part.true" };

        /// <summary>
        /// The cases of one template for the seeds from 1 on.
        /// </summary>
        internal static async Task<List<CaseInstance>> Make(string id, int seeds, int variants, CancellationToken token)
        {
            WaffleEvaluator ev = new WaffleEvaluator();
            LoadedSuites loaded = await ev.LoadSuitesAsync(new EvaluationRequest(), token).ConfigureAwait(false);
            List<CaseInstance> ret = new List<CaseInstance>();
            for (int seed = 1; seed <= seeds; seed++) ret.AddRange(ev.GenerateCases(loaded, WaffleEvaluator.Select(loaded, new List<string> { id }), variants, seed, 32768).Where(c => c.TemplateId == id));
            return ret;
        }

        internal static string Prompt(CaseInstance c)
        {
            return c.Sessions[0].Turns[0].User;
        }

        internal static string Reference(CaseInstance c)
        {
            return c.Sessions[0].Turns[0].Reference.Text;
        }

        /// <summary>
        /// The lines of the reference from the first one with a tag on, as "TAG: value" joined by a slash.
        /// </summary>
        internal static string Lines(CaseInstance c)
        {
            return String.Join(" / ", Reference(c).Split('\n').Where(l => Regex.IsMatch(l, @"^[A-Z]+( \d)?: ", RegexOptions.CultureInvariant, _Timeout)));
        }

        internal static Match One(string text, string pattern)
        {
            Match m = Regex.Match(text, pattern, RegexOptions.CultureInvariant | RegexOptions.Singleline, _Timeout);
            if (!m.Success) throw new InvalidOperationException("no " + pattern + " in: " + text);
            return m;
        }

        internal static List<Match> All(string text, string pattern)
        {
            return Regex.Matches(text, pattern, RegexOptions.CultureInvariant | RegexOptions.Multiline, _Timeout).ToList();
        }

        internal static int Int(string text)
        {
            return Int32.Parse(text, System.Globalization.CultureInfo.InvariantCulture);
        }
    }
}
