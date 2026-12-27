namespace Waffle.Generators.Reasoning.Zebra
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text.RegularExpressions;
    using Waffle.Exceptions;
    using Waffle.Generators.Computed;
    using Waffle.Graders;

    /// <summary>
    /// houseRows: the reply gives the right values for every house. Arg rows holds one line per house with its values
    /// separated by commas. The last line, table row or list for a house counts, with its values in any order. One result
    /// for the whole arrangement. Thread safe (stateless).
    /// </summary>
    public class HouseRowsChecker : ICaseChecker
    {
        /// <summary>
        /// Checker name.
        /// </summary>
        public const string CheckerName = "houseRows";

        private static readonly Regex _Start = new Regex(@"^[\s>*_#|+-]*(?:\d+[.)]\s+)?[*_]*(?:house\s*(?:no\.?|number|#)?\s*(?<n>\d+)|(?<=\|[\s*_]*)(?<n>\d+)(?=[\s*_]*\|))", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(2));

        /// <inheritdoc />
        public string Name
        {
            get { return CheckerName; }
        }

        /// <inheritdoc />
        public List<CheckResult> Check(CheckerContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            string? text = null;
            if (context.Check.Args == null || !context.Check.Args.TryGetValue("rows", out text) || String.IsNullOrWhiteSpace(text)) throw new GraderException("houseRows check '" + context.Check.Id + "' needs Args[\"rows\"].");
            List<List<string>> rows = text.Split('\n').Select(r => r.Split(',', StringSplitOptions.TrimEntries).ToList()).ToList();
            List<string> words = rows.SelectMany(r => r).ToList();
            Dictionary<int, List<string>> given = Read(context.Response, words, rows[0].Count);
            for (int h = 0; h < rows.Count; h++)
            {
                List<string>? found;
                if (!given.TryGetValue(h + 1, out found)) return Result(context, false, "no line for house " + (h + 1));
                if (!found.ToHashSet(StringComparer.Ordinal).SetEquals(rows[h])) return Result(context, false, "house " + (h + 1) + " has " + String.Join(", ", found.Distinct()) + ", expected " + String.Join(", ", rows[h]));
            }
            return Result(context, true, "all " + rows.Count + " houses are right");
        }

        private static Dictionary<int, List<string>> Read(string response, List<string> words, int needed)
        {
            Dictionary<int, List<string>> ret = new Dictionary<int, List<string>>();
            string[] lines = response.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                Match m = _Start.Match(lines[i]);
                int number;
                if (!m.Success || !Int32.TryParse(m.Groups["n"].Value, NumberStyles.None, CultureInfo.InvariantCulture, out number)) continue;
                List<string> found = AnswerReader.Named(AnswerReader.Clean(lines[i].Substring(m.Index + m.Length)), words);
                // A heading for the house, with its values in a list below.
                for (int j = i + 1; found.Distinct().Count() < needed && j < lines.Length && !_Start.IsMatch(lines[j]) && (lines[j].Trim().Length > 0 || found.Count < 1); j++)
                    found.AddRange(AnswerReader.Named(AnswerReader.Clean(lines[j]), words));
                if (found.Distinct().Count() >= needed) ret[number] = found;
            }
            return ret;
        }

        private static List<CheckResult> Result(CheckerContext context, bool passed, string evidence)
        {
            return new List<CheckResult> { CheckResults.Make(context.Check, passed, "checker", evidence) };
        }
    }
}
