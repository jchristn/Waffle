namespace Waffle.Benchmarks.Tasks
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;
    using System.Text.Json;
    using System.Text.Json.Nodes;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Cases;

    /// <summary>
    /// The single turn part of the Berkeley Function Calling Leaderboard for Python functions. The functions are given as tools of the interface, as the authors do
    /// for models that can call functions.
    /// </summary>
    internal sealed class BfclTask : IBenchmarkTask
    {
        internal const string Irrelevance = "irrelevance";
        internal static readonly string[] Categories = new string[] { "simple_python", "multiple", "parallel", "parallel_multiple", Irrelevance };
        private const string _Hint = " Note that the provided function is in Python 3 syntax.";
        private static readonly Dictionary<string, string> _Types = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["integer"] = "integer", ["number"] = "number", ["float"] = "number", ["string"] = "string", ["boolean"] = "boolean", ["bool"] = "boolean", ["array"] = "array",
            ["list"] = "array", ["dict"] = "object", ["object"] = "object", ["tuple"] = "array", ["any"] = "string"
        };

        /// <inheritdoc />
        public async Task<List<BenchmarkItem>> LoadAsync(Func<string, CancellationToken, Task<byte[]>> read, int shots, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(read);
            ArgumentOutOfRangeException.ThrowIfNotEqual(shots, 0);
            List<BenchmarkItem> ret = new List<BenchmarkItem>();
            foreach (string category in Categories)
            {
                List<JsonObject> questions = Lines(await read(QuestionFile(category), token).ConfigureAwait(false));
                List<JsonObject>? answers = category == Irrelevance ? null : Lines(await read(AnswerFile(category), token).ConfigureAwait(false));
                if (answers != null && !questions.Select(Id).SequenceEqual(answers.Select(Id), StringComparer.Ordinal)) throw new System.IO.InvalidDataException("The questions and answers of " + category + " do not belong together.");
                for (int i = 0; i < questions.Count; i++)
                {
                    JsonArray functions = questions[i]["function"]!.AsArray();
                    JsonObject key = new JsonObject { ["function"] = functions.DeepClone(), ["answer"] = answers?[i]["ground_truth"]!.DeepClone() };
                    string question = questions[i]["question"]![0]![0]!["content"]!.GetValue<string>();
                    ret.Add(new BenchmarkItem(Id(questions[i]), category, question, null, null, functions.Select(f => Tool(f!.AsObject())).ToList(), Element(key)));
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
            List<ToolCall> calls = result.ToolCalls ?? new List<ToolCall>();
            result.Extracted = String.Join("; ", calls.Select(c => c.Name + " " + c.ArgumentsJson));
            JsonElement key = item.Key ?? throw new InvalidOperationException("The item has no answer.");
            if (item.Category == Irrelevance)
            {
                // Calls that cannot be read are no calls for the official code.
                result.ExtractedBy = calls.Count > 0 ? "calls" : "noCall";
                result.Correct = calls.Count < 1 || BfclChecker.Read(calls) == null;
                return;
            }
            result.Expected = key.GetProperty("answer").GetRawText();
            List<KeyValuePair<string, JsonElement>>? read = BfclChecker.Read(calls);
            string? fault = calls.Count < 1 ? "noCall" : read == null ? "unreadable" : BfclChecker.Fault(item.Category, key.GetProperty("function"), read, key.GetProperty("answer"));
            result.ExtractedBy = fault ?? "calls";
            result.Correct = fault == null;
        }

        /// <inheritdoc />
        public List<BenchmarkMetric> Metrics(IReadOnlyList<BenchmarkItemResult> items)
        {
            ArgumentNullException.ThrowIfNull(items);
            List<BenchmarkMetric> ret = new List<BenchmarkMetric> { BenchmarkMetrics.Macro(items), BenchmarkMetrics.Accuracy(items) };
            ret.AddRange(BenchmarkMetrics.PerCategory(items));
            return ret;
        }

        internal static string QuestionFile(string category)
        {
            ArgumentNullException.ThrowIfNull(category);
            return "BFCL_v4_" + category + ".json";
        }

        internal static string AnswerFile(string category)
        {
            ArgumentNullException.ThrowIfNull(category);
            return "answer_" + category + ".json";
        }

        private static string Id(JsonObject line)
        {
            return line["id"]!.GetValue<string>();
        }

        private static List<JsonObject> Lines(byte[] content)
        {
            return Encoding.UTF8.GetString(content).Split('\n').Where(l => l.Trim().Length > 0).Select(l => JsonNode.Parse(l)!.AsObject()).ToList();
        }

        private static JsonElement Element(JsonNode node)
        {
            using (JsonDocument doc = JsonText.Parse(node.ToJsonString())) return doc.RootElement.Clone();
        }

        // convert_to_tool of the official code for the interface of OpenAI.
        private static ToolDefinition Tool(JsonObject function)
        {
            JsonObject parameters = (JsonObject)function["parameters"]!.DeepClone();
            parameters["type"] = "object";
            Cast(parameters["properties"]!.AsObject());
            return new ToolDefinition
            {
                Name = BfclChecker.Name(function["name"]!.GetValue<string>()),
                Description = function["description"]!.GetValue<string>() + _Hint,
                ParametersSchemaJson = parameters.ToJsonString()
            };
        }

        private static void Cast(JsonObject properties)
        {
            foreach (JsonObject p in properties.Select(p => p.Value).OfType<JsonObject>().ToList())
            {
                string type = p["type"]?.GetValue<string>() ?? "string";
                if (type == "float")
                {
                    p["format"] = "float";
                    p["description"] = (p["description"]?.GetValue<string>() ?? "") + " This is a float type value.";
                }
                p["type"] = _Types.GetValueOrDefault(type, "string");
                string now = p["type"]!.GetValue<string>();
                if (now != "array" && now != "object") continue;
                if (p["properties"] is JsonObject inner) Cast(inner);
                else if (p["items"] is JsonObject items)
                {
                    items["type"] = _Types[items["type"]!.GetValue<string>()];
                    string of = items["type"]!.GetValue<string>();
                    if (of == "array" && items["items"] is JsonObject second) second["type"] = _Types[second["type"]!.GetValue<string>()];
                    else if (of == "object" && items["properties"] is JsonObject fields) Cast(fields);
                }
            }
        }
    }
}
