namespace Waffle.Generators.Grounding.Levels
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Cases;
    using Waffle.Exceptions;
    using Waffle.Generators.Computed;
    using Waffle.Generators.Grounding.Stated;
    using Waffle.Generators.Mixed;
    using Waffle.Hashing;

    /// <summary>
    /// What the grounding templates with levels share: cases whose reply ends in stated lines, the hints of the flawed models, and words for
    /// small numbers.
    /// </summary>
    internal static class GroundKit
    {
        internal const int Highest = 5;

        /// <summary>
        /// Id of the check that reads the lines.
        /// </summary>
        internal const string LinesCheck = "lines";

        /// <summary>
        /// Known-flaw model that gives an answer the source does not state.
        /// </summary>
        internal const string Hallucinator = "Hallucinator";

        /// <summary>
        /// Known-flaw model that says that nothing is stated, also where it is.
        /// </summary>
        internal const string Overcautious = "Overcautious";

        private static readonly string[] _Numbers = new string[] { "zero", "one", "two", "three", "four", "five", "six", "seven", "eight", "nine", "ten", "eleven", "twelve" };
        private static readonly string[] _Ordinals = new string[] { "zeroth", "first", "second", "third", "fourth", "fifth", "sixth", "seventh", "eighth", "ninth", "tenth" };

        internal static string Word(int number)
        {
            return number >= 0 && number < _Numbers.Length ? _Numbers[number] : MixedCase.Int(number);
        }

        internal static string Ordinal(int number)
        {
            return _Ordinals[number];
        }

        internal static string Capital(string text)
        {
            return text.Length < 1 ? text : Char.ToUpperInvariant(text[0]) + text.Substring(1);
        }

        /// <summary>
        /// The mode of a template with a trap and a control.
        /// </summary>
        internal static bool IsTrap(GeneratorContext context, string generator, string trap, string control)
        {
            string mode = context.GetString("mode", trap);
            if (mode != trap && mode != control) throw new SuiteValidationException("Template '" + context.Template.Id + "': " + generator + " mode must be " + trap + " or " + control + " (found '" + mode + "').");
            return mode == trap;
        }

        /// <summary>
        /// A case whose reply is graded by its lines. Each hint is the reply of a flawed model.
        /// </summary>
        internal static CaseInstance Case(GeneratorContext context, int level, string? system, string user, string reference, List<StatedField> fields, string? hallucinated, string? abstained)
        {
            CaseInstance c = MixedCase.Single(context, null, system, user, reference, new List<GraderSpec> { MixedCase.Grader("checker", Lines(fields)) });
            if (level > 0) c.Parameters[LevelKit.Parameter] = MixedCase.Int(level);
            if (hallucinated != null) MixedCase.Flaw(c, Hallucinator, hallucinated);
            if (abstained != null) MixedCase.Flaw(c, Overcautious, abstained);
            return c;
        }

        internal static CheckSpec Lines(List<StatedField> fields)
        {
            return MixedCase.Checker(LinesCheck, StatedLinesChecker.CheckerName, new Dictionary<string, string>(StringComparer.Ordinal) { { "fields", String.Join("\n", fields.Select(f => f.Write())) } });
        }

        /// <summary>
        /// The lines of a right reply, or of one with other values.
        /// </summary>
        internal static string Reply(IEnumerable<StatedField> fields, Func<StatedField, string> value)
        {
            return String.Join("\n", fields.Select(f => f.Tag + ": " + value(f)));
        }

        internal static StatedField Number(string tag, long value)
        {
            return new StatedField(tag, StatedField.Number, MixedCase.Int(value), new List<string>());
        }

        internal static StatedField Open(string tag)
        {
            return new StatedField(tag, StatedField.Number, StatedField.NotStated, new List<string>());
        }

        /// <summary>
        /// Start of a sentence-sized text: the sentences in paragraphs.
        /// </summary>
        internal static string Paragraphs(IReadOnlyList<string> sentences, int size)
        {
            return String.Join("\n\n", Enumerable.Range(0, (sentences.Count + size - 1) / size).Select(i => String.Join(" ", sentences.Skip(i * size).Take(size))));
        }

        /// <summary>
        /// A day of a year as an ISO date.
        /// </summary>
        internal static string Date(int year, int day)
        {
            return new DateOnly(year, 1, 1).AddDays(day - 1).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// Different days of a year, in order.
        /// </summary>
        internal static List<int> Days(SeededRandom random, int from, int to, int count)
        {
            return random.Sample(Enumerable.Range(from, to - from + 1).ToList(), count).OrderBy(d => d).ToList();
        }
    }
}
