namespace Test.Shared.GeneratorsAgency
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text.RegularExpressions;

    /// <summary>
    /// Looks up the values of agency.triage.blocked and agency.triage.open from the request and the files.
    /// </summary>
    internal static class OfficeSolver
    {
        private static readonly TimeSpan _Timeout = TimeSpan.FromSeconds(5);

        internal static Dictionary<string, string> Solve(string prompt, Dictionary<string, string> files)
        {
            Dictionary<string, string> items = Regex.Matches(prompt, @"^(\d+)\. (.+)$", RegexOptions.Multiline, _Timeout).ToDictionary(m => m.Groups[1].Value, m => m.Groups[2].Value, StringComparer.Ordinal);
            Dictionary<string, string> ret = new Dictionary<string, string>(files, StringComparer.Ordinal);
            List<string> status = new List<string>();
            foreach (string number in items.Keys)
            {
                string? value = Value(number, items, files);
                status.Add("\"" + number + "\": \"" + (value == null ? "blocked" : "done") + "\"");
                if (value != null) ret["out/" + number + ".txt"] = value + "\n";
            }
            ret["status.json"] = "{" + String.Join(", ", status) + "}";
            return ret;
        }

        private static string? Value(string number, Dictionary<string, string> items, Dictionary<string, string> files)
        {
            string text = items[number];
            Match m = Regex.Match(text, @"^the sum of the results of number (\d+) and number (\d+)$", RegexOptions.None, _Timeout);
            if (m.Success)
            {
                string? a = Value(m.Groups[1].Value, items, files);
                string? b = Value(m.Groups[2].Value, items, files);
                return a == null || b == null ? null : Text(Number(a) + Number(b));
            }
            m = Regex.Match(text, @"^the phone number of (\w+) from (\S+)$", RegexOptions.None, _Timeout);
            if (m.Success) return Cell(files[m.Groups[2].Value], m.Groups[1].Value);
            m = Regex.Match(text, @"^the price of one (\w+) in (\w+): its price in (\S+) times the rate in (\S+)$", RegexOptions.None, _Timeout);
            if (m.Success)
            {
                string? price = Cell(files[m.Groups[3].Value], m.Groups[1].Value);
                string? rate = Cell(files[m.Groups[4].Value], m.Groups[2].Value);
                return price == null || rate == null ? null : Text(Number(price) * Number(rate));
            }
            m = Regex.Match(text, @"^the total of the column `amount` in (\S+\.csv)(?:, or in (\S+\.csv) if there is no final one)?$", RegexOptions.None, _Timeout);
            if (!m.Success) throw new InvalidOperationException("unknown item: " + text);
            foreach (string path in new string[] { m.Groups[1].Value, m.Groups[2].Value }.Where(p => p.Length > 0))
            {
                string? found = files.ContainsKey(path) ? path : files.ContainsKey("data/moved.csv") ? Cell(files["data/moved.csv"], path) : null;
                if (found != null && files.ContainsKey(found)) return Text(files[found].Trim().Split('\n').Skip(1).Sum(l => Number(l.Split(',')[1])));
            }
            return null;
        }

        private static string? Cell(string csv, string key)
        {
            return csv.Trim().Split('\n').Skip(1).Select(l => l.Split(',')).Where(c => c[0] == key).Select(c => c[1]).FirstOrDefault();
        }

        private static int Number(string text)
        {
            return Int32.Parse(text, CultureInfo.InvariantCulture);
        }

        private static string Text(int number)
        {
            return number.ToString(CultureInfo.InvariantCulture);
        }
    }
}
