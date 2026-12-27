namespace Waffle.Benchmarks.Tasks
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text;
    using System.Text.Json;
    using System.Text.RegularExpressions;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Benchmarks.Text;

    /// <summary>
    /// GSM8K with the English MGSM instruction and answer rule of simple-evals (OpenAI, MIT License). A reply without a number after "Answer" is read by
    /// its last \boxed number, or by its last number; the metric answerLine shows the score without these two rules.
    /// </summary>
    internal sealed class Gsm8kTask : IBenchmarkTask
    {
        private const string _Instruction = "Solve this math problem. Give the reasoning steps before giving the final answer on the last line by itself in the format of \"Answer:\". Do not add anything other than the integer answer after \"Answer:\".\n\n";
        private const string _AnswerLine = "answerLine";
        private static readonly Regex _Numbers = PythonText.Pattern(@"[0-9]+(?:\.[0-9]*)?");
        private static readonly Regex _Boxed = PythonText.Pattern(@"\\boxed\{([^{}]*)\}");

        public async Task<List<BenchmarkItem>> LoadAsync(Func<string, CancellationToken, Task<byte[]>> read, int shots, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(read);
            ArgumentOutOfRangeException.ThrowIfNotEqual(shots, 0);
            string text = Encoding.UTF8.GetString(await read(BenchmarkCatalog.Gsm8kTest, token).ConfigureAwait(false));
            List<BenchmarkItem> ret = new List<BenchmarkItem>();
            foreach (string line in text.Split('\n').Where(l => l.Trim().Length > 0))
            {
                using (JsonDocument doc = JsonDocument.Parse(line))
                {
                    string answer = doc.RootElement.GetProperty("answer").GetString()!;
                    string expected = answer.Substring(answer.LastIndexOf("####", StringComparison.Ordinal) + 4).Replace(",", "", StringComparison.Ordinal).Trim();
                    // The data set has no identifiers, so an item is named by its line.
                    ret.Add(new BenchmarkItem((ret.Count + 1).ToString(CultureInfo.InvariantCulture), "", _Instruction + doc.RootElement.GetProperty("question").GetString()!, expected));
                }
            }
            return ret;
        }

        public void Score(BenchmarkItem item, string response, BenchmarkItemResult result)
        {
            ArgumentNullException.ThrowIfNull(item);
            ArgumentNullException.ThrowIfNull(response);
            ArgumentNullException.ThrowIfNull(result);
            result.Expected = item.Expected;
            int answer = response.LastIndexOf("Answer", StringComparison.Ordinal);
            result.ExtractedBy = _AnswerLine;
            result.Extracted = answer < 0 ? null : LastNumber(response.Substring(answer));
            if (result.Extracted == null)
            {
                result.ExtractedBy = "boxed";
                result.Extracted = _Boxed.Matches(response).Select(m => LastNumber(m.Groups[1].Value)).LastOrDefault(n => n != null);
            }
            if (result.Extracted == null)
            {
                result.ExtractedBy = "lastNumber";
                result.Extracted = LastNumber(response);
            }
            if (result.Extracted == null) result.ExtractedBy = null;
            result.Correct = Same(result.Extracted, item.Expected);
        }

        public List<BenchmarkMetric> Metrics(IReadOnlyList<BenchmarkItemResult> items)
        {
            ArgumentNullException.ThrowIfNull(items);
            return new List<BenchmarkMetric>
            {
                BenchmarkMetrics.Accuracy(items),
                BenchmarkMetrics.Share(_AnswerLine, "Correct answers in the line that the prompt asks for", items.Count(i => i.Correct && String.Equals(i.ExtractedBy, _AnswerLine, StringComparison.Ordinal)), items.Count)
            };
        }

        private static string? LastNumber(string text)
        {
            return _Numbers.Matches(text.Replace(",", "", StringComparison.Ordinal)).LastOrDefault()?.Value.TrimEnd('.');
        }

        // 18, 18.0 and 18.00 are one answer.
        private static bool Same(string? a, string? b)
        {
            decimal x;
            decimal y;
            return Decimal.TryParse(a, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out x) && Decimal.TryParse(b, NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out y) && x == y;
        }
    }
}
