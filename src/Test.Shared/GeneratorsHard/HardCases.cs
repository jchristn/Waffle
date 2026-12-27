namespace Test.Shared.GeneratorsHard
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.RegularExpressions;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.GeneratorsText;
    using Waffle.Cases;
    using Waffle.Graders;

    /// <summary>
    /// Helpers for the tests of the templates with levels.
    /// </summary>
    internal static class HardCases
    {
        internal static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

        /// <summary>
        /// The templates that one reply answers, with their highest level.
        /// </summary>
        internal static readonly IReadOnlyDictionary<string, int> Single = new SortedDictionary<string, int>(StringComparer.Ordinal)
        {
            { "reasoning.puzzle.zebra", 5 }, { "reasoning.contest.math", 5 }, { "reasoning.story.changes", 5 }, { "reasoning.state.procedure", 5 }, { "reasoning.sufficiency.twins", 4 },
            { "instructions.combined.lines", 5 }, { "context.tracking.registers", 5 }, { "context.aggregation.ledger", 5 },
            { "code.execution.output", 5 }, { "code.execution.input", 5 }, { "code.function.tests", 4 }
        };

        internal static Task<List<CaseInstance>> Make(string id, int variants, int seed, CancellationToken token)
        {
            return TextCases.GenerateAsync(id, variants, seed, 32768, token);
        }

        internal static string Prompt(CaseInstance c)
        {
            return c.Sessions[0].Turns[0].User;
        }

        internal static string Reference(CaseInstance c)
        {
            return c.Sessions[0].Turns[0].Reference.Text;
        }

        // The value of the answer line of the reference.
        internal static string Key(CaseInstance c)
        {
            return Reference(c).Split("ANSWER: ")[1].Trim();
        }

        internal static CheckSpec Check(CaseInstance c)
        {
            return c.Graders[0].Checks[0];
        }

        internal static string One(string text, string pattern)
        {
            Match m = Regex.Match(text, pattern, RegexOptions.CultureInvariant | RegexOptions.Singleline, Timeout);
            if (!m.Success) throw new InvalidOperationException("no " + pattern + " in: " + text);
            return m.Groups[1].Value;
        }

        // The groups of a pattern that fits the whole text, or null.
        internal static string[]? Groups(string text, string pattern)
        {
            Match m = Regex.Match(text, "^(?:" + pattern + ")$", RegexOptions.CultureInvariant | RegexOptions.Singleline, Timeout);
            return m.Success ? m.Groups.Cast<Group>().Skip(1).Select(g => g.Value).ToArray() : null;
        }

        internal static List<long> Numbers(string text)
        {
            return Regex.Matches(text, @"-?\d+", RegexOptions.CultureInvariant, Timeout).Select(m => Int64.Parse(m.Value, System.Globalization.CultureInfo.InvariantCulture)).ToList();
        }

        // Whether a check of this kind passes for a reply.
        internal static async Task<bool> Passes(string checker, Dictionary<string, string> args, string reply, CancellationToken token)
        {
            CaseInstance c = new CaseInstance { CaseId = "test", TemplateId = "test", Dimension = "reasoning", SubDimension = "reasoning.test" };
            c.Sessions.Add(new SessionScript { Turns = new List<TurnScript> { new TurnScript { User = "test" } } });
            c.Graders.Add(new GraderSpec { Type = "checker", Checks = new List<CheckSpec> { new CheckSpec { Id = "test", Checker = checker, Args = args } } });
            return await Score(c, reply, token).ConfigureAwait(false) >= 1;
        }

        internal static async Task<double> Score(CaseInstance c, string reply, CancellationToken token)
        {
            return (await TextCases.GradeAsync(c, reply, token).ConfigureAwait(false)).Score;
        }
    }
}
