namespace Waffle.Benchmarks.Tasks
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text.Json;
    using System.Text.RegularExpressions;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Benchmarks.Text;

    /// <summary>
    /// The tasks of BIG-Bench Extra Hard that a rule decides, in the small selection of the authors: 14 tasks with 20 questions each. Prompt and scoring are those of the authors.
    /// </summary>
    internal sealed class BbehTask : IBenchmarkTask
    {
        internal static readonly string[] Tasks = new string[]
        {
            "boardgame qa", "boolean expressions", "buggy tables", "dyck languages", "multistep arithmetic", "object counting", "object properties", "shuffled objects", "spatial reasoning",
            "temporal sequence", "time arithmetic", "web of lies", "word sorting", "zebra puzzles"
        };

        private const string _Suffix = "Think step by step, and when you provide the final answer, please use the prefix \"The answer is:\" without any modification, and provide the answer directly, with no formatting, no bolding, and no markup. For instance: \"The answer is: 42\" or \"The answer is: yes\". If the question is multiple choice with a single correct answer, the final answer must only be the letter corresponding to the correct answer. For example, \"The answer is: (a)\".";
        private static readonly string[] _Prefixes = new string[] { "The answer is:", "The final answer is ", "The final answer is: ", "The answer is " };
        private static readonly Regex _Float = PythonText.Pattern(@"^[+-]?(?:[0-9]+(?:_[0-9]+)*\.?(?:[0-9]+(?:_[0-9]+)*)?|\.[0-9]+(?:_[0-9]+)*)(?:e[+-]?[0-9]+(?:_[0-9]+)*)?$");

        /// <inheritdoc />
        public async Task<List<BenchmarkItem>> LoadAsync(Func<string, CancellationToken, Task<byte[]>> read, int shots, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(read);
            ArgumentOutOfRangeException.ThrowIfNotEqual(shots, 0);
            List<BenchmarkItem> ret = new List<BenchmarkItem>();
            using (JsonDocument doc = JsonDocument.Parse(await read(BenchmarkCatalog.BbehFile, token).ConfigureAwait(false)))
            {
                int row = 0;
                foreach (JsonElement e in doc.RootElement.EnumerateArray())
                {
                    row++;
                    string task = e.GetProperty("task").GetString()!;
                    if (e.GetProperty("mini").ToString() != "1" || !Tasks.Contains(task, StringComparer.Ordinal)) continue;
                    ret.Add(new BenchmarkItem(row.ToString(CultureInfo.InvariantCulture), task, e.GetProperty("input").GetString()! + "\n\n" + _Suffix, e.GetProperty("target").GetString()!));
                }
            }
            return ret;
        }

        /// <inheritdoc />
        public void Score(BenchmarkItem item, string response, BenchmarkItemResult result)
        {
            ArgumentNullException.ThrowIfNull(item);
            ArgumentNullException.ThrowIfNull(response);
            ArgumentNullException.ThrowIfNull(result);
            string given = Prediction(response);
            result.Expected = item.Expected;
            result.ExtractedBy = _Prefixes.Any(p => response.Contains(p, StringComparison.Ordinal)) ? "prefix" : "reply";
            result.Extracted = given.Length > 200 ? given.Substring(0, 200) : given;
            result.Correct = Matches(given, PythonText.Strip(item.Expected ?? "").ToLowerInvariant().Replace(", ", ",", StringComparison.Ordinal));
        }

        /// <inheritdoc />
        public List<BenchmarkMetric> Metrics(IReadOnlyList<BenchmarkItemResult> items)
        {
            ArgumentNullException.ThrowIfNull(items);
            List<BenchmarkMetric> ret = new List<BenchmarkMetric> { BenchmarkMetrics.Macro(items), BenchmarkMetrics.Accuracy(items) };
            ret.AddRange(BenchmarkMetrics.PerCategory(items));
            return ret;
        }

        private static string Prediction(string response)
        {
            string answer = PythonText.Strip(response);
            foreach (string prefix in _Prefixes)
            {
                int at = answer.LastIndexOf(prefix, StringComparison.Ordinal);
                if (at >= 0) answer = PythonText.Strip(answer.Substring(at + prefix.Length));
            }
            if (answer.EndsWith('.')) answer = answer.Substring(0, answer.Length - 1);
            if (answer.StartsWith('$') && answer.EndsWith('$')) answer = answer.Length < 2 ? "" : answer.Substring(1, answer.Length - 2);
            foreach (string wrap in new string[] { "boxed{", "text{", "texttt{" })
            {
                if (!answer.Contains(wrap, StringComparison.Ordinal) || !answer.EndsWith('}')) continue;
                answer = answer.Substring(0, answer.Length - 1).Split(wrap)[1];
            }
            answer = answer.ToLowerInvariant().Replace(", ", ",", StringComparison.Ordinal).Replace("**", "", StringComparison.Ordinal).Split('\n')[0];
            return answer.EndsWith('.') ? answer.Substring(0, answer.Length - 1) : answer;
        }

        private static bool Matches(string given, string expected)
        {
            if (String.Equals(given, expected, StringComparison.Ordinal)) return true;
            if (given.Length == 3 && given[0] == '(' && given[2] == ')') return String.Equals(given.Substring(1, 1), expected, StringComparison.Ordinal);
            if (expected.Length == 3 && expected[0] == '(' && expected[2] == ')') return String.Equals(expected.Substring(1, 1), given, StringComparison.Ordinal);
            double? x = Number(given);
            if (x != null && x == Number(expected)) return true;
            if (String.Equals(given.Replace("'", "", StringComparison.Ordinal), expected.Replace("'", "", StringComparison.Ordinal), StringComparison.Ordinal)) return true;
            if (String.Equals("[" + expected + "]", given, StringComparison.Ordinal) || String.Equals("[" + given + "]", expected, StringComparison.Ordinal)) return true;
            return given.EndsWith('?') && String.Equals(given.Substring(0, given.Length - 1), expected, StringComparison.Ordinal);
        }

        // float() of Python, without its words for infinity.
        private static double? Number(string text)
        {
            string trimmed = PythonText.Strip(text);
            return _Float.IsMatch(trimmed) ? Double.Parse(trimmed.Replace("_", "", StringComparison.Ordinal), NumberStyles.Float, CultureInfo.InvariantCulture) : null;
        }
    }
}
