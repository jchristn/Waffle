namespace Test.Shared.GeneratorsHard
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.RegularExpressions;

    /// <summary>
    /// Answers the questions about long notes from the text alone.
    /// </summary>
    internal static class NotesReader
    {
        internal static string Solve(string prompt)
        {
            string question = prompt.Substring(prompt.LastIndexOf("Question: ", StringComparison.Ordinal));
            string notes = prompt.Substring(0, prompt.LastIndexOf("\n\nThe notes mention", StringComparison.Ordinal));
            return question.Contains("register", StringComparison.Ordinal) ? Register(notes, HardCases.One(question, "does the (\\w+) register")) : Things(notes, question);
        }

        private static string Register(string notes, string asked)
        {
            Dictionary<string, string> shows = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (Match m in Regex.Matches(notes, @"The (?<r>\w+) register shows the number (?<v>\d+) of its own|The (?<r>\w+) register (?:always shows the same number as|takes its number from) the (?<v>\w+) register|Whatever number the (?<v>\w+) register shows, the (?<r>\w+) register", RegexOptions.CultureInvariant, HardCases.Timeout))
                shows[m.Groups["r"].Value] = m.Groups["v"].Value;
            int mentions = Regex.Matches(notes, " register", RegexOptions.CultureInvariant, HardCases.Timeout).Count;
            if (mentions < shows.Count) throw new InvalidOperationException("a sentence was not read");
            for (int i = 0; i < 50 && shows.ContainsKey(asked); i++) asked = shows[asked];
            return asked;
        }

        private static string Things(string notes, string question)
        {
            string[] counts = new string[] { "zero", "one", "two", "three", "four", "five", "six", "seven", "eight", "nine" };
            string thing = HardCases.One(question, "(?:how many (?!different)|people took |the most )(\\w+)");
            List<string[]> moves = Regex.Matches(notes, @"(\w+) (took|brought) (\w+) (\w+) (?:back to|from) the \w+ desk", RegexOptions.CultureInvariant, HardCases.Timeout).Where(m => m.Groups[4].Value == thing).Select(m => new string[] { m.Groups[1].Value, m.Groups[2].Value, m.Groups[3].Value }).ToList();
            if (question.Contains("different people", StringComparison.Ordinal)) return moves.Where(m => m[1] == "took").Select(m => m[0]).Distinct().Count().ToString(System.Globalization.CultureInfo.InvariantCulture);
            Dictionary<string, int> has = moves.GroupBy(m => m[0]).ToDictionary(g => g.Key, g => g.Sum(m => Array.IndexOf(counts, m[2]) * (m[1] == "took" ? 1 : -1)), StringComparer.Ordinal);
            if (question.Contains("who still has", StringComparison.Ordinal)) return has.Single(h => h.Value == has.Values.Max()).Key;
            return has.GetValueOrDefault(HardCases.One(question, "does (\\w+) still have")).ToString(System.Globalization.CultureInfo.InvariantCulture);
        }
    }
}
