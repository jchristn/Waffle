namespace Waffle.Generators.Computed
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Cases;
    using Waffle.Exceptions;
    using Waffle.Generators.Text;

    /// <summary>
    /// Levels of the templates with computed keys. The option levels lists the levels that the variants go through in
    /// turn; a level that is listed twice comes twice as often. The level is a parameter of the case.
    /// </summary>
    internal static class LevelKit
    {
        internal const string Parameter = "level";
        private const string _Option = "levels";

        /// <summary>
        /// Known-flaw model that answers with the usual slip: a forgotten condition, a swapped pair, the first guess.
        /// </summary>
        internal const string Guesser = "Guesser";

        // The level of this variant, from the option levels.
        internal static int Pick(GeneratorContext context, int highest)
        {
            ArgumentNullException.ThrowIfNull(context);
            List<int> levels = context.GetIntList(_Option, Enumerable.Range(1, highest).ToList());
            if (levels.Count < 1 || levels.Any(l => l < 1 || l > highest)) throw new SuiteValidationException("Template '" + context.Template.Id + "' option 'levels' must list levels from 1 to " + highest + ".");
            return levels[context.Variant % levels.Count];
        }

        // The level of this variant, or 0 when the template has no levels, as in the suites of 0.1.0. A generator makes the
        // cases of that version then.
        internal static int PickOrNone(GeneratorContext context, int highest)
        {
            ArgumentNullException.ThrowIfNull(context);
            return context.GetIntList(_Option, new List<int>()).Count < 1 ? 0 : Pick(context, highest);
        }

        // Which of the kinds of a level this variant uses, so that all of them come up before one comes again.
        internal static int Turn(GeneratorContext context, int kinds)
        {
            ArgumentNullException.ThrowIfNull(context);
            int cycle = Math.Max(1, context.GetIntList(_Option, new List<int> { 1 }).Count);
            return (context.Variant / cycle + context.Variant % cycle + Start(context, kinds)) % kinds;
        }

        // Where a template starts in a list that its variants go through.
        internal static int Start(GeneratorContext context, int count)
        {
            return (int)(Hashing.SeededRandom.From(context.Seed, context.Template.Id, "turn").NextUInt64() % (ulong)count);
        }

        // A case with one answer line that the computedAnswer checker reads.
        internal static CaseInstance Answered(GeneratorContext context, int level, string prompt, string reference, string kind, string expected, string? options)
        {
            CaseInstance c = CaseKit.Single(context, null, null, prompt, reference);
            c.Parameters[Parameter] = CaseKit.I(level);
            CaseKit.Grader(c, "checker", Answer("answer", kind, expected, options));
            return c;
        }

        internal static CheckSpec Answer(string id, string kind, string expected, string? options)
        {
            Dictionary<string, string> args = new Dictionary<string, string>(StringComparer.Ordinal) { { "kind", kind }, { "expected", expected } };
            if (options != null) args["options"] = options;
            return CaseKit.Checker(id, ComputedAnswerChecker.CheckerName, args);
        }
    }
}
