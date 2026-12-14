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
        private static readonly Regex _Step = new Regex(@"^\s*(?:[-*]\s*)?\**step\s*(\d+)\**\s*[:.)\-]\s*(.*)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));
        private static readonly Regex _Integer = new Regex(@"-?\d[\d,]*", RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));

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
            Dictionary<int, long> values = new Dictionary<int, long>();
            foreach (string line in ResponseText.Lines(context.Response))
            {
                Match m = _Step.Match(line);
                if (!m.Success) continue;
                int n = Int32.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
                MatchCollection numbers = _Integer.Matches(m.Groups[2].Value);
                if (numbers.Count == 0) continue;
                long v;
                if (!Int64.TryParse(numbers[numbers.Count - 1].Value.TrimEnd(',').Replace(",", "", StringComparison.Ordinal), NumberStyles.Integer, CultureInfo.InvariantCulture, out v)) continue;
                seen.Add(n);
                if (!values.ContainsKey(n)) values[n] = v;
            }
            List<int> want = Enumerable.Range(1, expected.Count).ToList();
            bool inOrder = seen.SequenceEqual(want);
            string orderEvidence = inOrder ? "steps 1 to " + expected.Count + " reported in order" : "steps reported as " + (seen.Count == 0 ? "none" : String.Join(", ", seen)) + ", expected 1 to " + expected.Count + " in order";
            string? wrong = null;
            for (int i = 0; i < expected.Count && wrong == null; i++)
            {
                long v;
                if (!values.TryGetValue(i + 1, out v)) wrong = "step " + (i + 1) + " missing";
                else if (v != expected[i]) wrong = "step " + (i + 1) + " reads " + v + " (the last number on its line), expected " + expected[i];
            }
            return new List<CheckResult>
            {
                CheckResults.Make(context.Check, context.Check.Id + ".order", inOrder, "checker", orderEvidence),
                CheckResults.Make(context.Check, context.Check.Id + ".values", wrong == null, "checker", wrong ?? "all values correct")
            };
        }
    }
}
