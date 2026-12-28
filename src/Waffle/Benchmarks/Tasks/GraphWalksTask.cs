namespace Waffle.Benchmarks.Tasks
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.IO;
    using System.Linq;
    using System.Text.Json;
    using System.Text.RegularExpressions;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Benchmarks.Data;
    using Waffle.Benchmarks.Text;

    /// <summary>
    /// GraphWalks: follow the edges of a graph that fills the context. Prompts and grading are those of the authors. Of the sizes, those of about 14,000, 28,000 and 55,000
    /// characters are used.
    /// </summary>
    internal sealed class GraphWalksTask : IBenchmarkTask
    {
        private const int _Shortest = 10000;
        private const int _Longest = 70000;
        private static readonly Regex _List = PythonText.Pattern(@"\[.*\]");

        /// <inheritdoc />
        public async Task<List<BenchmarkItem>> LoadAsync(Func<string, CancellationToken, Task<byte[]>> read, int shots, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(read);
            ArgumentOutOfRangeException.ThrowIfNotEqual(shots, 0);
            Dictionary<string, List<object?>> table = ParquetReader.Read(await read(BenchmarkCatalog.GraphWalksFile, token).ConfigureAwait(false));
            List<BenchmarkItem> ret = new List<BenchmarkItem>();
            for (int i = 0; i < table["prompt"].Count; i++)
            {
                long size = (long)table["prompt_chars"][i]!;
                if (size < _Shortest || size >= _Longest) continue;
                string category = (string)table["problem_type"][i]! + "-" + (size < 20000 ? "14k" : size < 40000 ? "28k" : "55k");
                string nodes = JsonSerializer.Serialize((List<string>)table["answer_nodes"][i]!, BenchmarkJsonContext.Default.ListString);
                // The data set has no identifiers, so an item is named by its row.
                ret.Add(new BenchmarkItem((i + 1).ToString(CultureInfo.InvariantCulture), category, (string)table["prompt"][i]!, nodes));
            }
            return ret;
        }

        /// <inheritdoc />
        public void Score(BenchmarkItem item, string response, BenchmarkItemResult result)
        {
            ArgumentNullException.ThrowIfNull(item);
            ArgumentNullException.ThrowIfNull(response);
            ArgumentNullException.ThrowIfNull(result);
            HashSet<string> truth = JsonSerializer.Deserialize(item.Expected ?? "[]", BenchmarkJsonContext.Default.ListString)!.ToHashSet(StringComparer.Ordinal);
            string line = response.Substring(response.LastIndexOf('\n') + 1);
            Match list = _List.Match(line);
            result.Expected = item.Expected;
            result.Extracted = null;
            result.ExtractedBy = null;
            result.Points = 0;
            if (line.Contains("Final Answer:", StringComparison.Ordinal) && list.Success)
            {
                HashSet<string> named = list.Value.Trim('[', ']').Split(',').Select(PythonText.Strip).Where(n => n.Length > 0).ToHashSet(StringComparer.Ordinal);
                result.Extracted = String.Join(", ", named);
                result.ExtractedBy = "lastLine";
                int shared = named.Count(truth.Contains);
                result.Points = truth.Count + named.Count == 0 ? 1 : 2.0 * shared / (truth.Count + named.Count);
            }
            result.Correct = result.Points == 1;
        }

        /// <inheritdoc />
        public List<BenchmarkMetric> Metrics(IReadOnlyList<BenchmarkItemResult> items)
        {
            ArgumentNullException.ThrowIfNull(items);
            List<BenchmarkMetric> ret = new List<BenchmarkMetric> { BenchmarkMetrics.Mean("f1", "Mean F1 of the named nodes", items), BenchmarkMetrics.Share("exact", "Answers with exactly the right nodes", items.Count(i => i.Correct), items.Count) };
            ret.AddRange(BenchmarkMetrics.PerCategory(items));
            return ret;
        }
    }
}
