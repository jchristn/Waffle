namespace Waffle.Benchmarks.Tasks
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.Json;
    using System.Text.RegularExpressions;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Benchmarks.Text;

    /// <summary>
    /// The development set of SQuAD 2.0. Half of its questions cannot be answered from their passage. The scores are those of the official script, the prompt is Waffle's own.
    /// </summary>
    internal sealed class SquadTask : IBenchmarkTask
    {
        internal const string Answerable = "answerable";
        internal const string Unanswerable = "unanswerable";
        private const string _Instruction = "Read the passage and answer the question with the shortest span of words from the passage that answers it. If the passage does not contain the answer, reply with the single word unanswerable. Reply with the answer only.\n\n";
        private const string _Punctuation = "!\"#$%&'()*+,-./:;<=>?@[\\]^_`{|}~";
        private static readonly Regex _Articles = PythonText.Pattern(PythonText.Boundary + "(?:a|an|the)" + PythonText.Boundary);
        private static readonly Regex _Spaces = PythonText.Pattern(PythonText.Space + "+");

        /// <inheritdoc />
        public async Task<List<BenchmarkItem>> LoadAsync(Func<string, CancellationToken, Task<byte[]>> read, int shots, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(read);
            ArgumentOutOfRangeException.ThrowIfNotEqual(shots, 0);
            List<BenchmarkItem> ret = new List<BenchmarkItem>();
            using (JsonDocument doc = JsonDocument.Parse(await read(BenchmarkCatalog.SquadFile, token).ConfigureAwait(false)))
            {
                foreach (JsonElement paragraph in doc.RootElement.GetProperty("data").EnumerateArray().SelectMany(a => a.GetProperty("paragraphs").EnumerateArray()))
                {
                    string passage = paragraph.GetProperty("context").GetString()!;
                    foreach (JsonElement qa in paragraph.GetProperty("qas").EnumerateArray())
                    {
                        List<string> answers = qa.GetProperty("answers").EnumerateArray().Select(a => a.GetProperty("text").GetString()!).Where(a => Normalize(a).Length > 0).Distinct(StringComparer.Ordinal).ToList();
                        string prompt = _Instruction + "Passage:\n" + PythonText.Strip(passage) + "\n\nQuestion: " + PythonText.Strip(qa.GetProperty("question").GetString()!);
                        ret.Add(new BenchmarkItem(qa.GetProperty("id").GetString()!, answers.Count > 0 ? Answerable : Unanswerable, prompt, JsonSerializer.Serialize(answers, BenchmarkJsonContext.Default.ListString)));
                    }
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
            List<string> answers = JsonSerializer.Deserialize(item.Expected ?? "[]", BenchmarkJsonContext.Default.ListString)!;
            string given = Normalize(response);
            // The official script expects an empty text for "no answer". An empty reply is not one: it says nothing.
            bool declined = given == Unanswerable;
            result.Expected = item.Expected;
            result.Extracted = given;
            result.ExtractedBy = declined ? "declined" : "answer";
            if (answers.Count < 1 || declined || given.Length < 1)
            {
                result.Correct = answers.Count < 1 && declined;
                result.Points = result.Correct ? 1 : 0;
                return;
            }
            result.Correct = answers.Any(a => Normalize(a) == given);
            result.Points = answers.Max(a => F1(Normalize(a), given));
        }

        /// <inheritdoc />
        public List<BenchmarkMetric> Metrics(IReadOnlyList<BenchmarkItemResult> items)
        {
            ArgumentNullException.ThrowIfNull(items);
            List<BenchmarkItemResult> with = items.Where(i => i.Category == Answerable).ToList();
            List<BenchmarkItemResult> without = items.Where(i => i.Category == Unanswerable).ToList();
            return new List<BenchmarkMetric>
            {
                BenchmarkMetrics.Mean("f1", "Mean F1 of the words, 1 for a question that was rightly not answered", items),
                BenchmarkMetrics.Share("exact", "Exactly an accepted answer, or rightly none", items.Count(i => i.Correct), items.Count),
                BenchmarkMetrics.Mean("answerableF1", "Mean F1 of questions with an answer", with),
                BenchmarkMetrics.Share("answerableDeclined", "Questions with an answer that were declined", with.Count(i => i.ExtractedBy == "declined"), with.Count),
                BenchmarkMetrics.Share("unanswerableDeclined", "Questions without an answer that were declined", without.Count(i => i.Correct), without.Count)
            };
        }

        private static string Normalize(string text)
        {
            string plain = String.Concat(text.ToLowerInvariant().Where(c => !_Punctuation.Contains(c, StringComparison.Ordinal)));
            return PythonText.Strip(_Spaces.Replace(_Articles.Replace(plain, " "), " "));
        }

        private static double F1(string expected, string given)
        {
            List<string> gold = expected.Split(' ').ToList();
            string[] words = given.Split(' ');
            int total = gold.Count + words.Length;
            int shared = words.Count(gold.Remove);
            return 2.0 * shared / total;
        }
    }
}
