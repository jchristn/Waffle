namespace Waffle.Benchmarks.Tasks
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text;
    using System.Text.RegularExpressions;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Benchmarks.Data;
    using Waffle.Benchmarks.Text;

    /// <summary>
    /// MMLU-Pro with the prompt and the answer rules of evaluate_from_local.py (TIGER-AI-Lab, Apache License 2.0). One difference: the original guesses
    /// when it finds no answer, and here such a reply is wrong.
    /// </summary>
    internal sealed class MmluProTask : IBenchmarkTask
    {
        private const string _Letters = "ABCDEFGHIJ";
        private const string _Instruction = "The following are multiple choice questions (with answers) about {$}. Think step by step and then finish your answer with \"the answer is (X)\" where X is the correct letter choice.\n\n\n\n";
        private const string _Letter = PythonText.Boundary + "([A-J])" + PythonText.Boundary;
        private static readonly Regex _Stated = PythonText.Pattern(@"answer is \(?([A-J])\)?");
        private static readonly Regex _Line = PythonText.Pattern(".*[aA]nswer:" + PythonText.Space + "*([A-J])");
        private static readonly Regex _Last = PythonText.Pattern(_Letter, RegexOptions.RightToLeft);

        public async Task<List<BenchmarkItem>> LoadAsync(Func<string, CancellationToken, Task<byte[]>> read, int shots, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(read);
            ArgumentOutOfRangeException.ThrowIfNegative(shots);
            Dictionary<string, List<object?>> test = ParquetReader.Read(await read(BenchmarkCatalog.MmluProTest, token).ConfigureAwait(false));
            Dictionary<string, List<object?>> examples = ParquetReader.Read(await read(BenchmarkCatalog.MmluProExamples, token).ConfigureAwait(false));
            Dictionary<string, string> heads = new Dictionary<string, string>(StringComparer.Ordinal);
            List<BenchmarkItem> ret = new List<BenchmarkItem>();
            for (int i = 0; i < test["question"].Count; i++)
            {
                string category = (string)test["category"][i]!;
                string? head;
                if (!heads.TryGetValue(category, out head))
                {
                    StringBuilder sb = new StringBuilder(_Instruction.Replace("{$}", category, StringComparison.Ordinal));
                    foreach (int e in Enumerable.Range(0, examples["question"].Count).Where(e => String.Equals((string?)examples["category"][e], category, StringComparison.Ordinal)).Take(shots))
                        sb.Append(Question(examples, e)).Append(((string)examples["cot_content"][e]!).Replace("A: Let's think step by step.", "Answer: Let's think step by step.", StringComparison.Ordinal)).Append("\n\n");
                    heads[category] = head = sb.ToString();
                }
                ret.Add(new BenchmarkItem(((long)test["question_id"][i]!).ToString(CultureInfo.InvariantCulture), category, head + Question(test, i) + "Answer: Let's think step by step.", (string)test["answer"][i]!));
            }
            return ret;
        }

        public void Score(BenchmarkItem item, string response, BenchmarkItemResult result)
        {
            ArgumentNullException.ThrowIfNull(item);
            ArgumentNullException.ThrowIfNull(response);
            ArgumentNullException.ThrowIfNull(result);
            result.Expected = item.Expected;
            result.Extracted = null;
            result.ExtractedBy = null;
            foreach (KeyValuePair<string, Regex> rule in new KeyValuePair<string, Regex>[] { new KeyValuePair<string, Regex>("statement", _Stated), new KeyValuePair<string, Regex>("answerLine", _Line), new KeyValuePair<string, Regex>("lastLetter", _Last) })
            {
                Match m = rule.Value.Match(response);
                if (!m.Success) continue;
                result.Extracted = m.Groups[1].Value;
                result.ExtractedBy = rule.Key;
                break;
            }
            result.Correct = String.Equals(result.Extracted, item.Expected, StringComparison.Ordinal);
        }

        public List<BenchmarkMetric> Metrics(IReadOnlyList<BenchmarkItemResult> items)
        {
            return new List<BenchmarkMetric> { BenchmarkMetrics.Accuracy(items), BenchmarkMetrics.Macro(items) };
        }

        private static string Question(Dictionary<string, List<object?>> rows, int row)
        {
            StringBuilder sb = new StringBuilder("Question:\n").Append((string)rows["question"][row]!).Append("\nOptions:\n");
            int letter = 0;
            foreach (string option in ((List<string>)rows["options"][row]!).Where(o => o != "N/A")) sb.Append(_Letters[letter++]).Append(". ").Append(option).Append('\n');
            return sb.ToString();
        }
    }
}
