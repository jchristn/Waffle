namespace Test.Shared.GeneratorsGrounding
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.Json;
    using System.Text.RegularExpressions;

    /// <summary>
    /// Answers the questions about tables from the prompt alone.
    /// </summary>
    internal static class TableReader
    {
        /// <summary>
        /// The amount that the question about the depots asks for, or NOT STATED.
        /// </summary>
        internal static string Shipments(string prompt)
        {
            Dictionary<string, int?> cells = new Dictionary<string, int?>(StringComparer.Ordinal);
            if (prompt.Contains("{\"depot\"", StringComparison.Ordinal))
            {
                using (JsonDocument doc = JsonDocument.Parse(prompt.Substring(prompt.IndexOf('['), prompt.IndexOf("\n]", StringComparison.Ordinal) + 2 - prompt.IndexOf('['))))
                    foreach (JsonElement row in doc.RootElement.EnumerateArray())
                        foreach (JsonProperty p in row.EnumerateObject().Skip(2)) cells[row.GetProperty("depot").GetString() + " " + row.GetProperty("goods").GetString() + " " + p.Name] = p.Value.ValueKind == JsonValueKind.Null ? null : p.Value.GetInt32();
            }
            else
            {
                List<string[]> rows = prompt.Split('\n').Where(l => l.StartsWith('|')).Select(l => l.Trim('|', ' ').Split('|', StringSplitOptions.TrimEntries)).ToList();
                foreach (string[] row in rows.Skip(2)) for (int i = 2; i < row.Length; i++) cells[row[0] + " " + row[1] + " " + rows[0][i]] = row[i] == "-" ? null : GroundCases.Int(row[i]);
            }
            foreach (Match m in GroundCases.All(prompt, @"^(?:Late report|Correction): (\w+), (\w+), (\w+), (\d+) boxes")) cells[m.Groups[1].Value + " " + m.Groups[2].Value + " " + m.Groups[3].Value] = GroundCases.Int(m.Groups[4].Value);
            string question = GroundCases.One(prompt, "Question: ([^\n]+)").Groups[1].Value;
            string goods = GroundCases.One(question, @"(?:boxes|kilograms) of (\w+)").Groups[1].Value;
            List<string> months = GroundCases.All(question, "January|February|March|April|May|June|July|August|September|October|November|December").Select(m => m.Value).ToList();
            Match weight = Regex.Match(prompt, "A box of " + goods + @" weighs (\d+) kg");
            bool kilograms = question.Contains("kilograms", StringComparison.Ordinal);
            if (kilograms && !weight.Success) return "NOT STATED";
            Match one = Regex.Match(question, @"did (\w+) send");
            List<string> plus = one.Success ? new List<string> { one.Groups[1].Value } : Depots(prompt, "north");
            List<string> minus = question.Contains("those in the south", StringComparison.Ordinal) ? Depots(prompt, "south") : new List<string>();
            int sum = 0;
            foreach (string depot in plus.Concat(minus))
                foreach (string month in months)
                {
                    if (!cells.TryGetValue(depot + " " + goods + " " + month, out int? n) || n == null) return "NOT STATED";
                    sum += plus.Contains(depot) ? n.Value : -n.Value;
                }
            return (sum * (kilograms ? GroundCases.Int(weight.Groups[1].Value) : 1)).ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// The branch that sold the most, and the one that the question names.
        /// </summary>
        internal static List<string> Best(string prompt)
        {
            List<string[]> rows = prompt.Split('\n').Where(l => l.StartsWith('|')).Select(l => l.Trim('|', ' ').Split('|', StringSplitOptions.TrimEntries)).Skip(2).ToList();
            string question = GroundCases.One(prompt, "Question: ([^\n]+)").Groups[1].Value;
            Match least = Regex.Match(question, @"at least (\d+) staff");
            List<string[]> counted = rows.Where(r => !least.Success || GroundCases.Int(r[1]) >= GroundCases.Int(least.Groups[1].Value)).OrderByDescending(r => r.Skip(2).Sum(GroundCases.Int)).ToList();
            if (counted[0].Skip(2).Sum(GroundCases.Int) == counted[1].Skip(2).Sum(GroundCases.Int)) throw new InvalidOperationException("a tie in: " + prompt);
            return new List<string> { counted[0][0], GroundCases.One(question, @"Why did (\w+) sell").Groups[1].Value };
        }

        private static List<string> Depots(string prompt, string region)
        {
            return Regex.Split(GroundCases.One(prompt, "Depots in the " + region + @": ([^.]+)\.").Groups[1].Value, ", | and ").ToList();
        }
    }
}
