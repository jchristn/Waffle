namespace Waffle.Benchmarks.Tasks
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;
    using System.Text.Json;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Benchmarks.Text;

    /// <summary>
    /// CRUXEval, prediction of the output: say what a short Python function returns. The prompt is the one of the authors with step by step reasoning. The values are
    /// compared without running any code.
    /// </summary>
    internal sealed class CruxEvalTask : IBenchmarkTask
    {
        private const string _Official = "answer";
        private const string _Before = "You are given a Python function and an assertion containing an input to the function. Complete the assertion with a literal (no unsimplified expressions, no function calls) containing the output when executing the provided code on the given input, even if the function is incorrect or incomplete. Do NOT output any extra information. Execute the program step by step before arriving at an answer, and provide the full assertion with the correct output in [ANSWER] and [/ANSWER] tags, following the examples.\n\n"
            + "[PYTHON]\ndef f(s):\n    s = s + s\n    return \"b\" + s + \"a\"\nassert f(\"hi\") == ??\n[/PYTHON]\n[THOUGHT]\nLet's execute the code step by step:\n\n"
            + "1. The function f is defined, which takes a single argument s.\n2. The function is called with the argument \"hi\", so within the function, s is initially \"hi\".\n"
            + "3. Inside the function, s is concatenated with itself, so s becomes \"hihi\".\n4. The function then returns a new string that starts with \"b\", followed by the value of s (which is now \"hihi\"), and ends with \"a\".\n"
            + "5. The return value of the function is therefore \"bhihia\".\n[/THOUGHT]\n[ANSWER]\nassert f(\"hi\") == \"bhihia\"\n[/ANSWER]\n\n[PYTHON]\n";

        /// <inheritdoc />
        public async Task<List<BenchmarkItem>> LoadAsync(Func<string, CancellationToken, Task<byte[]>> read, int shots, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(read);
            ArgumentOutOfRangeException.ThrowIfNotEqual(shots, 0);
            List<BenchmarkItem> ret = new List<BenchmarkItem>();
            foreach (string line in Encoding.UTF8.GetString(await read(BenchmarkCatalog.CruxEvalTest, token).ConfigureAwait(false)).Split('\n').Where(l => l.Trim().Length > 0))
            {
                using (JsonDocument doc = JsonText.Parse(line))
                {
                    string call = "f(" + doc.RootElement.GetProperty("input").GetString()! + ")";
                    string prompt = _Before + doc.RootElement.GetProperty("code").GetString()! + "\nassert " + call + " == ??\n[/PYTHON]\n[THOUGHT]\n";
                    string output = doc.RootElement.GetProperty("output").GetString()!;
                    if (PythonLiteral.Parse(output) == null) throw new System.IO.InvalidDataException("An output is not a literal: " + output);
                    using (JsonDocument key = JsonText.Parse("\"" + JsonEncodedText.Encode(call) + "\"")) ret.Add(new BenchmarkItem(doc.RootElement.GetProperty("id").GetString()!, "", prompt, output, null, null, key.RootElement.Clone()));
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
            string call = item.Key?.GetString() ?? throw new InvalidOperationException("The item has no call.");
            result.Expected = item.Expected;
            result.ExtractedBy = _Official;
            result.Extracted = Answer(response);
            result.Correct = Right(result.Extracted, call, item.Expected!);
            if (result.Correct) return;
            // Chat models often put the assertion in a block of code, which the official code runs as it is and so rejects.
            string plain = Answer(String.Join('\n', response.Split('\n').Where(l => !l.TrimStart().StartsWith("```", StringComparison.Ordinal))));
            if (!Right(plain, call, item.Expected!)) return;
            result.Extracted = plain;
            result.ExtractedBy = "block";
            result.Correct = true;
        }

        /// <inheritdoc />
        public List<BenchmarkMetric> Metrics(IReadOnlyList<BenchmarkItemResult> items)
        {
            ArgumentNullException.ThrowIfNull(items);
            return new List<BenchmarkMetric>
            {
                BenchmarkMetrics.Accuracy(items),
                BenchmarkMetrics.Share("official", "Correct without accepting a block of code around the answer", items.Count(i => i.Correct && i.ExtractedBy == _Official), items.Count)
            };
        }

        private static bool Right(string answer, string call, string expected)
        {
            // The official code rejects an answer that repeats the call.
            if (answer.Contains(call, StringComparison.Ordinal)) return false;
            string? value = PythonLiteral.Parse(answer);
            return value != null && String.Equals(value, PythonLiteral.Parse(expected), StringComparison.Ordinal);
        }

        // postprocess_generation of the official code. A server of chat models does not stop at the closing tag, so the text is cut there.
        private static string Answer(string response)
        {
            string text = response;
            int start = text.IndexOf("[ANSWER]", StringComparison.Ordinal);
            if (start >= 0) text = text.Substring(start + 8);
            int end = text.IndexOf("[/ANSWER]", StringComparison.Ordinal);
            if (end >= 0) text = text.Substring(0, end);
            int next = text.IndexOf("[ANSWER]", StringComparison.Ordinal);
            if (next >= 0) text = text.Substring(0, next);
            string[] sides = text.Split("==");
            return PythonText.Strip(sides.Length > 1 ? sides[1] : sides[0]);
        }
    }
}
