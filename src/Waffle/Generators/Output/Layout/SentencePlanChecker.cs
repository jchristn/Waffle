namespace Waffle.Generators.Output.Layout
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text.RegularExpressions;
    using Waffle.Exceptions;
    using Waffle.Graders;

    /// <summary>
    /// sentencePlan: a text with one sentence on each line. Args words: the number of words of each sentence, separated by
    /// commas; optional contains (a word for each sentence, or nothing between two commas), starts (the first letter of each
    /// sentence) and avoid (words that occur nowhere, separated by commas). Results: &lt;id&gt;.count, &lt;id&gt;.words
    /// and, when they are asked for, &lt;id&gt;.contains, &lt;id&gt;.starts and &lt;id&gt;.avoid. Words are separated by
    /// spaces. Thread safe (stateless).
    /// </summary>
    public class SentencePlanChecker : ICaseChecker
    {
        /// <summary>
        /// Checker name.
        /// </summary>
        public const string CheckerName = "sentencePlan";

        /// <inheritdoc />
        public string Name
        {
            get { return CheckerName; }
        }

        /// <inheritdoc />
        public List<CheckResult> Check(CheckerContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            Dictionary<string, string> args = context.Check.Args ?? new Dictionary<string, string>();
            List<int> sizes = LayoutText.Counts(context, "words");
            List<string> lines = LayoutText.Lines(context.Response).Select(LayoutText.Plain).ToList();
            List<List<string>> words = lines.ConvertAll(LayoutText.Words);
            string? count = lines.Count != sizes.Count ? lines.Count + " lines, expected " + sizes.Count : null;
            for (int i = 0; i < lines.Count && count == null; i++)
            {
                if (!Regex.IsMatch(lines[i], @"[.!?][""'\u201d\u2019)]*$", RegexOptions.CultureInvariant, LayoutText.Timeout)) count = "line " + (i + 1) + " does not end like a sentence";
                else if (ResponseText.Sentences(lines[i]).Count != 1) count = "line " + (i + 1) + " has more than one sentence";
            }
            List<CheckResult> ret = new List<CheckResult> { One(context, "count", count) };
            ret.Add(One(context, "words", Each(words, sizes.Count, (w, i) => w.Count == sizes[i] ? null : w.Count + " words, expected " + sizes[i])));
            string? contains;
            if (args.TryGetValue("contains", out contains))
            {
                string[] wanted = contains.Split(',');
                if (wanted.Length != sizes.Count) throw new GraderException("sentencePlan check '" + context.Check.Id + "' needs one entry in contains for each sentence.");
                ret.Add(One(context, "contains", Each(words, sizes.Count, (w, i) => wanted[i].Length < 1 || w.Contains(wanted[i], StringComparer.OrdinalIgnoreCase) ? null : "without the word " + wanted[i])));
            }
            string? starts;
            if (args.TryGetValue("starts", out starts))
            {
                if (starts.Length != sizes.Count) throw new GraderException("sentencePlan check '" + context.Check.Id + "' needs one letter in starts for each sentence.");
                ret.Add(One(context, "starts", Each(words, sizes.Count, (w, i) => w.Count > 0 && Char.ToUpperInvariant(w[0][0]) == Char.ToUpperInvariant(starts[i]) ? null : "starts with another letter than " + starts[i])));
            }
            string? avoid;
            if (args.TryGetValue("avoid", out avoid))
            {
                string[] banned = avoid.Split(',');
                // A reply without the sentences did not avoid anything.
                string? found = lines.Count < sizes.Count ? "lines are missing" : Each(words, lines.Count, (w, i) => w.Where(x => banned.Contains(x, StringComparer.OrdinalIgnoreCase)).Select(x => "has the word " + x).FirstOrDefault());
                ret.Add(One(context, "avoid", found));
            }
            return ret;
        }

        // The first problem of a line, or null. A missing line is a problem.
        private static string? Each(List<List<string>> words, int count, Func<List<string>, int, string?> problem)
        {
            for (int i = 0; i < count; i++)
            {
                string? p = i < words.Count ? problem(words[i], i) : "is missing";
                if (p != null) return "line " + (i + 1).ToString(CultureInfo.InvariantCulture) + " " + p;
            }
            return null;
        }

        private static CheckResult One(CheckerContext context, string part, string? problem)
        {
            return CheckResults.Make(context.Check, context.Check.Id + "." + part, problem == null, "checker", problem ?? "as asked");
        }
    }
}
