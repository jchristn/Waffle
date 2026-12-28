namespace Waffle.Benchmarks.Tasks
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Numerics;
    using System.Text;
    using System.Text.Json;
    using System.Text.RegularExpressions;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Benchmarks.Text;

    /// <summary>
    /// Problems of levels 4 and 5 from the 500 test problems of MATH that PRM800K uses, limited to answers that are whole numbers. Those can be compared without algebra.
    /// </summary>
    internal sealed class MathTask : IBenchmarkTask
    {
        private const string _Before = "Solve the following math problem step by step. The last line of your response should be of the form Answer: $ANSWER (without quotes) where $ANSWER is the answer to the problem.\n\n";
        private const string _After = "\n\nRemember to put your answer on its own line after \"Answer:\", and you do not need to use a \\boxed command.";
        private static readonly Regex _Whole = PythonText.Pattern(@"^-?(?:[0-9]+|[0-9]{1,3}(?:,[0-9]{3})+)$");
        private static readonly Regex _Line = PythonText.Pattern(@"answer[ \t*]*:([^\n]+)", RegexOptions.IgnoreCase);
        private static readonly Regex _Comma = PythonText.Pattern(@"(?<=[0-9]),(?:\\!|\\ |\s)*(?=[0-9]{3}(?![0-9]))");
        private static readonly Regex _Number = PythonText.Pattern(@"-?[0-9]+(?:\.[0-9]+)?");
        private static readonly Regex _Formula = PythonText.Pattern(@"\\[dt]?frac|\\sqrt|\\pi|√|π|[0-9)}]\s*(?:/|\^\s*\{?\s*[0-9])");

        /// <inheritdoc />
        public async Task<List<BenchmarkItem>> LoadAsync(Func<string, CancellationToken, Task<byte[]>> read, int shots, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(read);
            ArgumentOutOfRangeException.ThrowIfNotEqual(shots, 0);
            List<BenchmarkItem> ret = new List<BenchmarkItem>();
            foreach (string line in Encoding.UTF8.GetString(await read(BenchmarkCatalog.MathTest, token).ConfigureAwait(false)).Split('\n').Where(l => l.Trim().Length > 0))
            {
                using (JsonDocument doc = JsonText.Parse(line))
                {
                    int level = doc.RootElement.GetProperty("level").GetInt32();
                    string answer = doc.RootElement.GetProperty("answer").GetString()!.Replace("\\!", "", StringComparison.Ordinal);
                    if (level < 4 || !_Whole.IsMatch(answer)) continue;
                    ret.Add(new BenchmarkItem(doc.RootElement.GetProperty("unique_id").GetString()!, "level" + (level == 4 ? "4" : "5"), _Before + doc.RootElement.GetProperty("problem").GetString()! + _After, answer.Replace(",", "", StringComparison.Ordinal)));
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
            result.Expected = item.Expected;
            Match? line = _Line.Matches(response).LastOrDefault();
            result.ExtractedBy = "answerLine";
            result.Extracted = line == null ? null : Whole(line.Groups[1].Value);
            if (line == null)
            {
                result.ExtractedBy = "boxed";
                result.Extracted = Whole(Boxed(response));
            }
            if (result.Extracted == null) result.ExtractedBy = null;
            result.Correct = result.Extracted != null && String.Equals(result.Extracted, item.Expected, StringComparison.Ordinal);
        }

        /// <inheritdoc />
        public List<BenchmarkMetric> Metrics(IReadOnlyList<BenchmarkItemResult> items)
        {
            ArgumentNullException.ThrowIfNull(items);
            List<BenchmarkMetric> ret = new List<BenchmarkMetric> { BenchmarkMetrics.Accuracy(items) };
            ret.AddRange(BenchmarkMetrics.PerCategory(items));
            return ret;
        }

        // The one whole number that an answer states, as "x = 1{,}001" does. Null when it states a formula, a broken number or several numbers.
        private static string? Whole(string? answer)
        {
            if (answer == null) return null;
            string text = _Comma.Replace(answer.Replace("{,}", ",", StringComparison.Ordinal), "");
            text = text.Substring(text.LastIndexOf('=') + 1).Replace('\u2212', '-');
            if (_Formula.IsMatch(text)) return null;
            List<string> numbers = _Number.Matches(text).Select(m => m.Value).ToList();
            if (numbers.Count != 1) return null;
            string number = numbers[0].Contains('.', StringComparison.Ordinal) ? numbers[0].TrimEnd('0').TrimEnd('.') : numbers[0];
            BigInteger value;
            return BigInteger.TryParse(number, System.Globalization.NumberStyles.AllowLeadingSign, System.Globalization.CultureInfo.InvariantCulture, out value) ? value.ToString(System.Globalization.CultureInfo.InvariantCulture) : null;
        }

        private static string? Boxed(string response)
        {
            const string start = "\\boxed{";
            int at = response.LastIndexOf(start, StringComparison.Ordinal);
            if (at < 0) return null;
            at += start.Length;
            int depth = 1;
            for (int i = at; i < response.Length; i++)
            {
                if (response[i] == '{') depth++;
                if (response[i] == '}') depth--;
                if (depth == 0) return response.Substring(at, i - at);
            }
            return null;
        }
    }
}
