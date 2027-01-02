namespace Waffle.Generators.Prose
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.RegularExpressions;
    using Waffle.Graders;

    /// <summary>
    /// attributed: wherever the reply speaks of something, it connects it with the right person or number, and it does so at least once. Args: "what",
    /// keywords of the thing; "who", the right value; "others", the values of the other things, one per line. Values are written as for
    /// statedFact. Lists, tables, headings with lists, and sentences in the active and passive voice are read; "she also" goes on with the person
    /// before it. Thread safe (stateless).
    /// </summary>
    public class AttributedChecker : ICaseChecker
    {
        /// <summary>
        /// Checker name.
        /// </summary>
        public const string CheckerName = "attributed";

        private static readonly Regex _Pronoun = new Regex(@"^\W*(?:and\s+|then\s+|also\s+)*(?:he|she|they|it|also|in\s+addition|additionally)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(2));

        /// <inheritdoc />
        public string Name
        {
            get { return CheckerName; }
        }

        /// <inheritdoc />
        public List<CheckResult> Check(CheckerContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            string what = ProseArgs.Need(context, "what");
            string who = ProseArgs.Need(context, "who");
            List<string> values = new List<string> { who };
            values.AddRange(ProseArgs.Lines(context, "others").Where(o => o != who));
            List<TextUnit> units = UnitReader.Read(context.Response);
            bool right = false;
            bool spoken = false;
            foreach (TextUnit unit in units)
            {
                string? at = ResponseText.FindKeyword(unit.Text, what);
                if (at == null) continue;
                spoken = true;
                List<string> named = Connected(units, unit, what, values);
                if (named.Count < 1) continue;
                if (named.Count > 1 || named[0] != who) return ProseArgs.Result(context, false, "connected with " + String.Join(" and ", named.Select(Value)) + ": " + ResponseText.Quote(unit.Text));
                right = true;
            }
            if (right) return ProseArgs.Result(context, true, "connected with " + Value(who));
            return ProseArgs.Result(context, false, spoken ? "mentioned, but not connected with " + Value(who) : "not mentioned");
        }

        // The values that a statement connects with the thing: those in its clause, else in the statement, else in what stands above it.
        private static List<string> Connected(List<TextUnit> units, TextUnit unit, string what, List<string> values)
        {
            List<KeyValuePair<TextMark, string>> marks = Marks(unit, values);
            List<string> all = marks.Select(m => m.Value).Distinct().ToList();
            if (all.Count == 1) return all;
            if (all.Count > 1)
            {
                List<string> ret = new List<string>();
                List<TextMark> clauses = UnitReader.Clauses(unit.Text);
                for (int i = 0; i < clauses.Count; i++)
                {
                    if (!ResponseText.ContainsKeyword(unit.Text.Substring(clauses[i].Start, clauses[i].Length), what)) continue;
                    List<string> here = new List<string>();
                    int at = i;
                    // A clause without a name goes on with the one before it, or belongs to the one after it: "the backup, run by Priya".
                    for (int k = i; k >= 0 && here.Count < 1; k--)
                    {
                        here = In(marks, clauses[k]);
                        at = k;
                    }
                    for (int k = i + 1; k < clauses.Count && here.Count < 1; k++)
                    {
                        here = In(marks, clauses[k]);
                        at = k;
                    }
                    // "Priya and Soren" are two people for one thing: a clause that is only a name belongs to its neighbor.
                    for (int k = at + 1; k < clauses.Count && IsOnlyValue(marks, clauses[k]); k++) here.AddRange(In(marks, clauses[k]));
                    for (int k = at - 1; k >= 0 && IsOnlyValue(marks, clauses[k]); k--) here.AddRange(In(marks, clauses[k]));
                    ret.AddRange(here);
                }
                return ret.Distinct().ToList();
            }
            for (int i = unit.Above.Count - 1; i >= 0; i--)
            {
                List<string> above = Marks(new TextUnit(unit.Above[i], new List<string>(), new List<string>(), -1), values).Select(m => m.Value).Distinct().ToList();
                if (above.Count > 0) return above;
            }
            if (unit.Previous >= 0 && _Pronoun.IsMatch(unit.Text))
            {
                List<KeyValuePair<TextMark, string>> before = Marks(units[unit.Previous], values);
                if (before.Count > 0) return before.Select(m => m.Value).Distinct().ToList();
            }
            return all;
        }

        private static bool IsOnlyValue(List<KeyValuePair<TextMark, string>> marks, TextMark clause)
        {
            return marks.Any(m => m.Key.Start == clause.Start && m.Key.End >= clause.End - 1);
        }

        private static List<string> In(List<KeyValuePair<TextMark, string>> marks, TextMark clause)
        {
            return marks.Where(m => m.Key.Start >= clause.Start && m.Key.Start < clause.End).Select(m => m.Value).Distinct().ToList();
        }

        private static List<KeyValuePair<TextMark, string>> Marks(TextUnit unit, List<string> values)
        {
            return values.SelectMany(v => ValueFinder.Find(unit.Text, v).Where(m => !PastReader.IsPast(unit, m, false)).Select(m => new KeyValuePair<TextMark, string>(m, v))).OrderBy(m => m.Key.Start).ToList();
        }

        private static string Value(string value)
        {
            return ResponseText.Quote(value.Substring(value.IndexOf(':', StringComparison.Ordinal) + 1).Split('|')[0]);
        }
    }
}
