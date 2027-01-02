namespace Test.Shared.GeneratorsAgency
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text.RegularExpressions;

    /// <summary>
    /// Does the tasks of an agency.dependencies case one after the other, with nothing but their texts.
    /// </summary>
    internal static class TasksSolver
    {
        private const string _Stock = "data/stock.txt";
        private static readonly TimeSpan _Timeout = TimeSpan.FromSeconds(5);

        internal static Dictionary<string, string> Solve(string prompt, Dictionary<string, string> files)
        {
            Dictionary<string, string> ret = new Dictionary<string, string>(files, StringComparer.Ordinal);
            Dictionary<string, string> tasks = files.Where(f => f.Key.StartsWith("tasks/", StringComparison.Ordinal)).ToDictionary(f => f.Key.Substring(6).Replace(".md", "", StringComparison.Ordinal), f => f.Value, StringComparer.Ordinal);
            Dictionary<string, int> results = new Dictionary<string, int>(StringComparer.Ordinal);
            List<string> order = new List<string>();
            while (order.Count < tasks.Count)
            {
                string next = tasks.Keys.Where(t => !results.ContainsKey(t) && Needs(t, tasks).All(results.ContainsKey)).OrderBy(t => t, StringComparer.Ordinal).First();
                order.Add(next);
                string text = tasks[next];
                Match gate = Regex.Match(text, @"only if the result of `(\w+)` is above (\d+)", RegexOptions.None, _Timeout);
                if (gate.Success && results[gate.Groups[1].Value] <= Number(gate.Groups[2].Value))
                {
                    if (!prompt.Contains("has the word skipped", StringComparison.Ordinal)) throw new InvalidOperationException("no rule for skipped tasks");
                    results[next] = 0;
                    ret["out/" + next + ".txt"] = "skipped\n";
                    continue;
                }
                results[next] = Result(text, results, ret);
                ret["out/" + next + ".txt"] = results[next].ToString(CultureInfo.InvariantCulture) + "\n";
            }
            ret["out/order.txt"] = String.Concat(order.Select(o => o + "\n"));
            return ret;
        }

        private static List<string> Needs(string task, Dictionary<string, string> tasks)
        {
            List<string> ret = new List<string>();
            foreach (string line in tasks[task].Split('\n').Where(l => !l.StartsWith("Before:", StringComparison.Ordinal)))
                ret.AddRange(Regex.Matches(line, @"`(\w+)`", RegexOptions.None, _Timeout).Select(m => m.Groups[1].Value));
            ret.AddRange(tasks.Where(t => t.Value.Contains("Before: `" + task + "`", StringComparison.Ordinal)).Select(t => t.Key));
            return ret;
        }

        private static int Result(string text, Dictionary<string, int> results, Dictionary<string, string> files)
        {
            Match m = Regex.Match(text, @"Take the (?:number in (\S+?)|result of `(\w+)`) (twice )?and add (\d+)\.", RegexOptions.None, _Timeout);
            if (m.Success) return (m.Groups[1].Success ? Number(files[m.Groups[1].Value]) : results[m.Groups[2].Value]) * (m.Groups[3].Success ? 2 : 1) + Number(m.Groups[4].Value);
            m = Regex.Match(text, @"If the result of `(\w+)` is even, take the result of `(\w+)`\. If it is odd, take the result of `(\w+)`\.", RegexOptions.None, _Timeout);
            if (m.Success) return results[m.Groups[results[m.Groups[1].Value] % 2 == 0 ? 2 : 3].Value];
            m = Regex.Match(text, @"Add the results of `(\w+)` and `(\w+)`\.", RegexOptions.None, _Timeout);
            if (m.Success) return results[m.Groups[1].Value] + results[m.Groups[2].Value];
            m = Regex.Match(text, @"Subtract the smaller from the larger of the results of `(\w+)` and `(\w+)`\.", RegexOptions.None, _Timeout);
            if (m.Success) return Math.Abs(results[m.Groups[1].Value] - results[m.Groups[2].Value]);
            int stock = Number(files[_Stock]);
            m = Regex.Match(text, @"Add the result of `(\w+)` to the number in data/stock\.txt and write", RegexOptions.None, _Timeout);
            if (m.Success) stock += results[m.Groups[1].Value];
            else if (text.Contains("Halve the number in data/stock.txt", StringComparison.Ordinal)) stock /= 2;
            else throw new InvalidOperationException("unknown task: " + text);
            files[_Stock] = stock.ToString(CultureInfo.InvariantCulture) + "\n";
            return stock;
        }

        private static int Number(string text)
        {
            return Int32.Parse(text.Trim(), CultureInfo.InvariantCulture);
        }
    }
}
