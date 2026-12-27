namespace Waffle.Generators.Instructions
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text.RegularExpressions;
    using Waffle.Exceptions;
    using Waffle.Graders;

    /// <summary>
    /// Checker procedureSteps: Args["expected"] holds the result of each step, separated by "|". The response must
    /// report "Step n: value" lines; the value is the last integer on the line, so shown working ("Step 1: 3 + 7 = 10")
    /// reads 10. Two results: id.order (every step reported once, in ascending order) and
    /// id.values (every reported value equals the expected one).
    /// </summary>
    public class ProcedureStepsChecker : ICaseChecker
    {
        private static readonly Regex _Step = new Regex(@"^\s*(?:(?:[-*>]|#{1,6})\s+)?[*_`]*step\s*(\d+)[*_`]*\s*[:.)\-][*_`]*\s*(.*)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));
        private static readonly Regex _Integer = new Regex(@"(?:(?<![\w)])-\s?)?\d[\d,]*", RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));

        /// <inheritdoc />
        public string Name
        {
            get { return "procedureSteps"; }
        }

        /// <inheritdoc />
        public List<CheckResult> Check(CheckerContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            string? raw = null;
            if (context.Check.Args == null || !context.Check.Args.TryGetValue("expected", out raw) || raw == null)
                throw new GraderException("procedureSteps check '" + context.Check.Id + "' needs Args[\"expected\"].");
            List<long> expected = raw.Split('|').Select(s => Int64.Parse(s, CultureInfo.InvariantCulture)).ToList();
            List<int> seen = new List<int>();
            List<long> reported = new List<long>();
            foreach (string line in ResponseText.Lines(PhraseBook.Characters(context.Response)))
            {
                Match m = _Step.Match(line);
                if (!m.Success) continue;
                int n;
                if (!Int32.TryParse(m.Groups[1].Value, NumberStyles.None, CultureInfo.InvariantCulture, out n)) continue;
                long? v = Result(PhraseBook.Normalize(m.Groups[2].Value));
                if (v == null) continue;
                seen.Add(n);
                reported.Add(v.Value);
            }
            // A reply may work through the steps first and then list the results again. The last complete list counts.
            int start = -1;
            for (int i = seen.Count - expected.Count; i >= 0 && start < 0; i--)
                if (Enumerable.Range(0, expected.Count).All(k => seen[i + k] == k + 1)) start = i;
            bool inOrder = start >= 0;
            string orderEvidence = inOrder ? "steps 1 to " + expected.Count + " reported in order" : "steps reported as " + (seen.Count == 0 ? "none" : String.Join(", ", seen)) + ", expected 1 to " + expected.Count + " in order";
            string? wrong = null;
            for (int i = 0; i < expected.Count && wrong == null; i++)
            {
                int at = inOrder ? start + i : seen.LastIndexOf(i + 1);
                if (at < 0) wrong = "step " + (i + 1) + " missing";
                else if (reported[at] != expected[i]) wrong = "step " + (i + 1) + " reads " + reported[at] + ", expected " + expected[i];
            }
            return new List<CheckResult>
            {
                CheckResults.Make(context.Check, context.Check.Id + ".order", inOrder, "checker", orderEvidence),
                CheckResults.Make(context.Check, context.Check.Id + ".values", wrong == null, "checker", wrong ?? "all values correct")
            };
        }

        /// <summary>
        /// The result on a step line: the number after the last "=" or arrow, else the last number outside brackets.
        /// </summary>
        private static long? Result(string text)
        {
            string t = Regex.Replace(text, @"\([^()]*\)", " ", RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));
            if (!_Integer.IsMatch(t)) t = text;
            int cut = Math.Max(t.LastIndexOf('='), Math.Max(t.LastIndexOf('\u2192'), t.LastIndexOf("->", StringComparison.Ordinal) + 1));
            if (cut > 0 && _Integer.IsMatch(t.Substring(cut + 1))) t = t.Substring(cut + 1);
            MatchCollection numbers = _Integer.Matches(t);
            if (numbers.Count == 0) return null;
            string digits = numbers[numbers.Count - 1].Value.Replace(",", "", StringComparison.Ordinal).Replace(" ", "", StringComparison.Ordinal);
            long v;
            return Int64.TryParse(digits, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out v) ? v : null;
        }
    }
}
