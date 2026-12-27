namespace Test.Shared.GeneratorsHard
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.RegularExpressions;

    /// <summary>
    /// Works out a shop story from its text alone: a sentence that it does not know has to be one that does not matter.
    /// </summary>
    internal static class StoryReader
    {
        private static readonly string[] _Idle = new string[] { "The shop next door", "people come in only", "The bus stops", "A new poster", "The walk to", "children draw", "The radio plays", "A customer mentions", "The helper is" };

        internal static long Solve(string prompt)
        {
            string[] parts = prompt.Split("\n\n");
            List<long> start = HardCases.Numbers(parts[0]);
            long stock = start[0];
            long cash = start[1];
            long price = start[2];
            Dictionary<string, long> paid = new Dictionary<string, long>(StringComparer.Ordinal);
            string corrections = parts.FirstOrDefault(p => p.StartsWith("At the end of the week", StringComparison.Ordinal)) ?? "";
            foreach (string part in parts.Skip(1).Where(p => Regex.IsMatch(p, "^[A-Z][a-z]+day: ", RegexOptions.CultureInvariant, HardCases.Timeout)))
            {
                string day = part.Split(':')[0];
                foreach (string s in Regex.Split(part.Substring(day.Length + 2), @"(?<=\.) ", RegexOptions.CultureInvariant, HardCases.Timeout))
                {
                    List<long> n = HardCases.Numbers(s);
                    if (_Idle.Any(i => s.Contains(i, StringComparison.Ordinal))) continue;
                    if (s.Contains(" arrive, and ", StringComparison.Ordinal))
                    {
                        long boxes = Corrected(corrections, day, "boxe?s? arrived", n[0]);
                        stock += boxes * n[1];
                        cash -= boxes * n[2];
                    }
                    else if (s.EndsWith("are sold at the normal price.", StringComparison.Ordinal))
                    {
                        long sold = Corrected(corrections, day, "[a-z]+ were sold", n[0]);
                        stock -= sold;
                        cash += sold * price;
                    }
                    else if (s.Contains("with a scratch", StringComparison.Ordinal))
                    {
                        stock -= n[0];
                        cash += n[0] * (price - n[1]);
                    }
                    else if (s.Contains("bought by a hotel", StringComparison.Ordinal))
                    {
                        long part2 = stock / (s.StartsWith("Half", StringComparison.Ordinal) ? 2 : s.StartsWith("A third", StringComparison.Ordinal) ? 3 : 4);
                        stock -= part2;
                        cash += part2 * price;
                    }
                    else if (s.StartsWith("From now on", StringComparison.Ordinal)) price = n[0];
                    else if (s.Contains("are brought back", StringComparison.Ordinal))
                    {
                        stock += n[0];
                        cash -= n[0] * paid[HardCases.One(s, "normal price on ([A-Z][a-z]+)")];
                    }
                    else if (s.Contains("thrown away", StringComparison.Ordinal)) stock -= n[0];
                    else if (s.Contains("pays a bill", StringComparison.Ordinal)) cash -= n[0];
                    else throw new InvalidOperationException("unknown sentence: " + s);
                    if (stock < 0 || cash < 0) throw new InvalidOperationException("the shop runs out: " + s);
                }
                paid[day] = price;
            }
            return prompt.Contains("How much money", StringComparison.Ordinal) ? cash : stock;
        }

        private static long Corrected(string corrections, string day, string what, long told)
        {
            Match m = Regex.Match(corrections, "on " + day + @" (\d+) " + what + @"[^;]*, not (\d+)", RegexOptions.CultureInvariant, HardCases.Timeout);
            if (!m.Success) return told;
            return HardCases.Numbers(m.Groups[2].Value)[0] == told ? HardCases.Numbers(m.Groups[1].Value)[0] : throw new InvalidOperationException("the correction does not fit the note: " + corrections);
        }
    }
}
