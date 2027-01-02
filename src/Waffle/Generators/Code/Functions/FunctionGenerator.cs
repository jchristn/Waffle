namespace Waffle.Generators.Code.Functions
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Text;
    using System.Text.Encodings.Web;
    using System.Text.Json;
    using System.Text.Json.Nodes;
    using Waffle.Cases;
    using Waffle.Generators.Code.Script;
    using Waffle.Generators.Computed;
    using Waffle.Generators.Text;
    using Waffle.Hashing;

    /// <summary>
    /// code.function.tests: write a Python function to a description with unusual rules. The scriptTests checker runs it
    /// over hidden inputs in an interpreter that can reach nothing else. The expected results come from code of Waffle, and
    /// a case is used only when its solution passes and every solution with a slip fails. Levels 1 to 4 have three
    /// families each, from one loop over a list to searches and simulations.
    /// </summary>
    public class FunctionGenerator : ICaseGenerator
    {
        /// <summary>
        /// Hidden tests of a case.
        /// </summary>
        public const int HiddenTests = 16;

        // What the interpreter knows, as the prompts say it.
        internal const string Language = "It knows functions (also nested and recursive), loops, conditions, comprehensions, lambda, numbers, strings, lists, tuples, dicts, sets and their usual built-in functions and methods. It has no import, class, try, raise, assert, yield and with, no *args parameters, no ** except as a power, and no f-strings or other text formatting.";

        /// <inheritdoc />
        public string Name
        {
            get { return "codeFunction"; }
        }

        /// <inheritdoc />
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            int level = LevelKit.Pick(context, 4);
            int family = LevelKit.Turn(context, 3);
            string name = "";
            for (int attempt = 0; attempt < 60; attempt++)
            {
                FunctionTask task = level < 3 ? SimpleTasks.Build(context.Random, level, family) : SearchTasks.Build(context.Random, level, family);
                name = task.Name;
                CaseInstance? c = Build(context, task);
                if (c == null) continue;
                c.Parameters[LevelKit.Parameter] = CaseKit.I(level);
                c.Parameters["family"] = task.Name;
                return new List<CaseInstance> { c };
            }
            throw new InvalidOperationException(context.Template.Id + ": no tests found that tell right from wrong for " + name + ".");
        }

        private static CaseInstance? Build(GeneratorContext context, FunctionTask task)
        {
            List<KeyValuePair<string, string>> tests = new List<KeyValuePair<string, string>>();
            HashSet<string> known = new HashSet<string>(StringComparer.Ordinal);
            for (int draw = 0; tests.Count < HiddenTests + 2 && draw < 200; draw++)
            {
                JsonArray input = task.Input(tests.Count);
                string text = Json(input);
                if (known.Add(text)) tests.Add(new KeyValuePair<string, string>(text, Json(task.Expected(input))));
            }
            if (tests.Count < HiddenTests + 2) return null;
            // The two examples are part of the prompt; the others stay hidden.
            List<string> slipped = task.Slipped();
            List<List<ScriptNode>> slips = slipped.Select(ScriptParser.Parse).ToList();
            List<KeyValuePair<string, string>> examples = Examples(task, tests, slips);
            if (examples.Count < 2 || examples[0].Value == examples[1].Value) return null;
            tests.RemoveAll(examples.Contains);
            if (tests.Select(t => t.Value).Distinct(StringComparer.Ordinal).Count() < 5) return null;
            List<ScriptNode> solution = ScriptParser.Parse(task.Solution);
            if (!tests.Concat(examples).All(t => Right(solution, task.Name, t))) throw new InvalidOperationException("The solution of " + task.Name + " is wrong for its own tests.");
            foreach (List<ScriptNode> program in slips)
            {
                // The larger inputs find a slip sooner.
                if (tests.AsEnumerable().Reverse().All(t => Right(program, task.Name, t))) return null;
            }

            StringBuilder sb = new StringBuilder("Write a Python function ").Append(task.Name).Append('(').Append(task.Parameters).Append(").\n\n").Append(task.Statement).Append("\n\nExamples:\n");
            foreach (KeyValuePair<string, string> t in examples) sb.Append("- ").Append(task.Name).Append('(').Append(t.Key.Substring(1, t.Key.Length - 2)).Append(") returns ").Append(t.Value).Append('\n');
            sb.Append("\nThe function is tested on other inputs, including very small ones, in a small Python interpreter. " + Language + " End your reply with the complete function in one code block.");
            CaseInstance c = CaseKit.Single(context, null, null, sb.ToString(), "```python\n" + task.Solution + "\n```");
            CaseKit.Grader(c, "checker", CaseKit.Checker("function", ScriptTestsChecker.CheckerName, new Dictionary<string, string>(StringComparer.Ordinal)
            {
                { "function", task.Name },
                { "tests", "[" + String.Join(",", tests.Select(t => "{\"args\":" + t.Key + ",\"expected\":" + t.Value + "}")) + "]" }
            }));
            CaseKit.Flaw(CaseKit.Turn(c), CodeGuesserHint.Name, "```python\n" + context.Random.Pick(slipped) + "\n```");
            return c;
        }

        // Two tests on which most of the slips show, so that the examples settle how the description is meant.
        private static List<KeyValuePair<string, string>> Examples(FunctionTask task, List<KeyValuePair<string, string>> tests, List<List<ScriptNode>> slips)
        {
            List<KeyValuePair<string, string>> open = tests.Skip(4).Where(t => t.Value.Length < 70 && t.Value != "0" && t.Value != "[]" && t.Value != "\"\"" && t.Value != "-1").Take(8).ToList();
            List<List<ScriptNode>> left = slips.ToList();
            List<KeyValuePair<string, string>> ret = new List<KeyValuePair<string, string>>();
            while (ret.Count < 2 && open.Count > 0)
            {
                KeyValuePair<string, string> best = open.MaxBy(t => left.Count(s => !Right(s, task.Name, t)));
                left.RemoveAll(s => !Right(s, task.Name, best));
                ret.Add(best);
                open.RemoveAll(t => t.Value == best.Value);
            }
            return ret;
        }

        internal static bool Right(List<ScriptNode> program, string function, KeyValuePair<string, string> test)
        {
            try
            {
                return ScriptValues.Matches(ScriptHost.Read(test.Value), ScriptHost.Call(program, function, ScriptHost.Arguments(test.Key)));
            }
            catch (ScriptException)
            {
                return false;
            }
        }

        // JSON with a space after commas, so that it reads like Python.
        internal static string Json(JsonNode value)
        {
            if (value is JsonArray list) return "[" + String.Join(", ", list.Select(i => Json(i!))) + "]";
            using (MemoryStream ms = new MemoryStream())
            {
                using (Utf8JsonWriter w = new Utf8JsonWriter(ms, new JsonWriterOptions { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping })) value.WriteTo(w);
                return Encoding.UTF8.GetString(ms.ToArray());
            }
        }
    }
}
