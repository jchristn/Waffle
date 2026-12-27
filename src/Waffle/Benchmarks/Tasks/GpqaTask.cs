namespace Waffle.Benchmarks.Tasks
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Text;
    using System.Text.RegularExpressions;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Benchmarks.Data;
    using Waffle.Benchmarks.Text;
    using Waffle.Exceptions;
    using Waffle.Hashing;

    /// <summary>
    /// GPQA Diamond from the file of the user, with the prompt and the answer rule of simple-evals (OpenAI, MIT License). Messages never hold text of a
    /// question.
    /// </summary>
    internal sealed class GpqaTask : IBenchmarkTask
    {
        private const string _Letters = "ABCD";
        private const string _Instruction = "Answer the following multiple choice question. The last line of your response should be of the following format: 'Answer: $LETTER' (without quotes) where LETTER is one of ABCD. Think step by step before answering.\n\n";
        private static readonly string[] _Options = new string[] { "Correct Answer", "Incorrect Answer 1", "Incorrect Answer 2", "Incorrect Answer 3" };
        private static readonly Regex _Answer = PythonText.Pattern(@"Answer[ \t]*:[ \t]*\$?([A-D])\$?", RegexOptions.IgnoreCase);

        public async Task<List<BenchmarkItem>> LoadAsync(Func<string, CancellationToken, Task<byte[]>> read, int shots, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(read);
            ArgumentOutOfRangeException.ThrowIfNotEqual(shots, 0);
            List<Dictionary<string, string>> rows;
            try
            {
                rows = CsvReader.Read(Encoding.UTF8.GetString(await read(BenchmarkCatalog.GpqaFile, token).ConfigureAwait(false)));
            }
            catch (InvalidDataException ex)
            {
                throw new WaffleException("The GPQA file cannot be read: " + ex.Message, ex);
            }
            string? lacking = _Options.Append("Question").Append("Record ID").FirstOrDefault(c => rows.Count < 1 || !rows[0].ContainsKey(c));
            if (lacking != null) throw new WaffleException("The GPQA file has no rows with the column '" + lacking + "'. Use gpqa_diamond.csv from the official source.");
            List<BenchmarkItem> ret = new List<BenchmarkItem>();
            foreach (Dictionary<string, string> row in rows)
            {
                List<string> order = SeededRandom.From(0, "gpqa", row["Record ID"]).Shuffle(_Options);
                StringBuilder sb = new StringBuilder(_Instruction).Append(row["Question"]).Append("\n\n");
                for (int i = 0; i < order.Count; i++) sb.Append(_Letters[i]).Append(") ").Append(row[order[i]]).Append('\n');
                string? domain;
                row.TryGetValue("High-level domain", out domain);
                ret.Add(new BenchmarkItem(row["Record ID"], domain ?? "", sb.ToString().TrimEnd('\n'), _Letters[order.IndexOf(_Options[0])].ToString()));
            }
            return ret;
        }

        public void Score(BenchmarkItem item, string response, BenchmarkItemResult result)
        {
            ArgumentNullException.ThrowIfNull(item);
            ArgumentNullException.ThrowIfNull(response);
            ArgumentNullException.ThrowIfNull(result);
            Match m = _Answer.Match(response);
            result.Expected = item.Expected;
            result.Extracted = m.Success ? m.Groups[1].Value.ToUpperInvariant() : null;
            result.ExtractedBy = m.Success ? "answerLine" : null;
            result.Correct = String.Equals(result.Extracted, item.Expected, StringComparison.Ordinal);
        }

        public List<BenchmarkMetric> Metrics(IReadOnlyList<BenchmarkItemResult> items)
        {
            return new List<BenchmarkMetric> { BenchmarkMetrics.Accuracy(items) };
        }
    }
}
