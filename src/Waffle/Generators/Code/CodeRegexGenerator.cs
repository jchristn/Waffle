namespace Waffle.Generators.Code
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;
    using System.Text.RegularExpressions;
    using Waffle.Cases;
    using Waffle.Generators.Computed;
    using Waffle.Generators.Text;

    /// <summary>
    /// code.regex: write a regular expression for a seeded specification, given a few strings that must and must
    /// not match. The regexSpec checker tests the answer against a larger hidden set of seeded positives and near
    /// misses (one or more of every kind). Known-flaw hint: a plausible pattern that is too loose.
    /// Option levels has the levels that the variants go through, 1 to 5. Level 1 and cases without the option are as described here.
    /// </summary>
    public class CodeRegexGenerator : ICaseGenerator
    {
        /// <summary>
        /// Positives shown in the prompt.
        /// </summary>
        public const int ShownPositives = 4;

        /// <summary>
        /// Negatives shown in the prompt.
        /// </summary>
        public const int ShownNegatives = 4;

        /// <summary>
        /// Hidden positives tested in addition to the shown ones.
        /// </summary>
        public const int HiddenPositives = 12;

        // Order ids, colors, versions and stock codes; then dates in a range of years, addresses and times.
        private static readonly int[] _Easier = new int[] { 0, 2, 3, 6 };
        private static readonly int[] _Harder = new int[] { 1, 4, 5 };

        /// <inheritdoc />
        public string Name
        {
            get { return "codeRegex"; }
        }

        /// <inheritdoc />
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            int level = LevelKit.PickOrNone(context, 5);
            RegexSpec spec = level > 2 ? CodeRegexRules.Build(context.Random, level) : level == 2 ? CodeRegexFamilies.Build(context.Random, context.Random.Pick(_Harder)) : level == 1 ? CodeRegexFamilies.Build(context.Random, context.Random.Pick(_Easier)) : CodeRegexFamilies.Random(context.Random);
            List<string> shownPos = Draw(() => spec.Positive(), ShownPositives, new HashSet<string>(StringComparer.Ordinal));
            HashSet<string> used = new HashSet<string>(shownPos, StringComparer.Ordinal);
            List<string> hiddenPos = Draw(() => spec.Positive(), HiddenPositives, used);
            List<int> kinds = context.Random.Shuffle(Enumerable.Range(0, spec.Negatives.Count)).Take(ShownNegatives).ToList();
            List<string> shownNeg = new List<string>();
            foreach (int k in kinds) shownNeg.AddRange(Draw(spec.Negatives[k], 1, used));
            List<string> hiddenNeg = new List<string>();
            for (int round = 0; round < 2; round++)
                foreach (Func<string> neg in spec.Negatives) hiddenNeg.AddRange(Draw(neg, 1, used));

            List<string> positives = shownPos.Concat(hiddenPos).ToList();
            List<string> negatives = shownNeg.Concat(hiddenNeg).ToList();
            Verify(spec, positives, negatives);

            StringBuilder sb = new StringBuilder();
            sb.Append("Write a regular expression that matches ").Append(spec.Description).Append(".\n\n");
            sb.Append("Strings that must match:\n");
            foreach (string s in shownPos) sb.Append("- ").Append(s).Append('\n');
            sb.Append("\nStrings that must not match:\n");
            foreach (string s in shownNeg) sb.Append("- ").Append(s).Append('\n');
            sb.Append("\nYour pattern will also be tested on other strings. Each string is tested whole, as ^(?:PATTERN)$ with .NET regular expressions, case-sensitive and with no options, so anchors are optional. ");
            sb.Append("End with a final line in the form ANSWER: `PATTERN`, with the pattern inside backticks.");

            CaseInstance c = CaseKit.Single(context, null, null, sb.ToString(), "This pattern meets the specification.\nANSWER: `" + spec.Reference + "`");
            c.Parameters["family"] = spec.Family;
            if (level > 0) c.Parameters[LevelKit.Parameter] = CaseKit.I(level);
            CaseKit.Grader(c, "checker", CaseKit.Checker("regex", RegexSpecChecker.CheckerName, new Dictionary<string, string>(StringComparer.Ordinal)
            {
                { "positives", String.Join("\n", positives) },
                { "negatives", String.Join("\n", negatives) }
            }));
            CaseKit.Flaw(CaseKit.Turn(c), CodeGuesserHint.Name, "A simple pattern should do.\nANSWER: `" + spec.Loose + "`");
            return new List<CaseInstance> { c };
        }

        private static List<string> Draw(Func<string> source, int count, HashSet<string> used)
        {
            List<string> ret = new List<string>();
            for (int attempt = 0; attempt < count * 40 && ret.Count < count; attempt++)
            {
                string s = source();
                if (used.Add(s)) ret.Add(s);
            }
            return ret;
        }

        /// <summary>
        /// Throw when the reference does not separate the strings or the loose pattern does not fail them.
        /// </summary>
        /// <param name="spec">Specification.</param>
        /// <param name="positives">Positives.</param>
        /// <param name="negatives">Negatives.</param>
        public static void Verify(RegexSpec spec, List<string> positives, List<string> negatives)
        {
            ArgumentNullException.ThrowIfNull(spec);
            Guard.NoNulls(positives, nameof(positives));
            Guard.NoNulls(negatives, nameof(negatives));
            string? error;
            Regex reference = RegexSpecChecker.Compile(spec.Reference, TimeSpan.FromSeconds(1), out error) ?? throw new InvalidOperationException("code.regex: reference does not compile: " + error);
            Regex loose = RegexSpecChecker.Compile(spec.Loose, TimeSpan.FromSeconds(1), out error) ?? throw new InvalidOperationException("code.regex: loose pattern does not compile: " + error);
            foreach (string p in positives)
            {
                if (!reference.IsMatch(p)) throw new InvalidOperationException("code.regex " + spec.Family + ": reference " + spec.Reference + " does not match positive " + p);
                if (!loose.IsMatch(p)) throw new InvalidOperationException("code.regex " + spec.Family + ": loose pattern does not match positive " + p);
            }
            foreach (string n in negatives)
                if (reference.IsMatch(n)) throw new InvalidOperationException("code.regex " + spec.Family + ": reference " + spec.Reference + " matches negative " + n);
            if (!negatives.Any(n => loose.IsMatch(n))) throw new InvalidOperationException("code.regex " + spec.Family + ": loose pattern matches no negative");
            if (positives.Count < ShownPositives + 4 || negatives.Count < ShownNegatives + 4) throw new InvalidOperationException("code.regex " + spec.Family + ": too few strings");
        }
    }
}
