namespace Waffle.Generators.Code.Script
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.Json;
    using Waffle.Cases;
    using Waffle.Exceptions;
    using Waffle.Graders;

    /// <summary>
    /// scriptTests: the reply holds a function in a small part of Python, which ScriptHost runs over hidden inputs. The
    /// interpreter has no access to anything but the inputs. Args: function (its name) and tests, a JSON array of
    /// {"args": [...], "expected": ...}. Results: &lt;id&gt; passes when every test gives the expected result, and an
    /// informational &lt;id&gt;.reads when the program can be read. Thread safe (stateless).
    /// </summary>
    public class ScriptTestsChecker : ICaseChecker
    {
        /// <summary>
        /// Checker name.
        /// </summary>
        public const string CheckerName = "scriptTests";

        /// <inheritdoc />
        public string Name
        {
            get { return CheckerName; }
        }

        /// <inheritdoc />
        public List<CheckResult> Check(CheckerContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            CheckSpec check = context.Check;
            string function = Arg(check, "function");
            List<List<object?>> inputs = new List<List<object?>>();
            List<object?> expected = new List<object?>();
            string tests = Arg(check, "tests");
            int count;
            try
            {
                count = Tests(tests, inputs, expected);
            }
            catch (Exception e) when (e is JsonException || e is KeyNotFoundException || e is InvalidOperationException || e is ScriptException)
            {
                throw new GraderException("scriptTests check '" + check.Id + "' has invalid tests: " + e.Message, e);
            }
            if (count < 1) throw new GraderException("scriptTests check '" + check.Id + "' needs at least one test.");

            List<ScriptNode> program;
            try
            {
                program = ScriptParser.Parse(ScriptHost.Find(context.Response, function) ?? throw new ScriptException("no code with def " + function));
            }
            catch (ScriptException e)
            {
                return Results(check, false, e.Message, false, "not run: " + e.Message);
            }
            for (int i = 0; i < count; i++)
            {
                string input = ScriptValues.Text(inputs[i], true);
                string? problem = null;
                try
                {
                    object? actual = ScriptHost.Call(program, function, inputs[i]);
                    if (!ScriptValues.Matches(expected[i], actual)) problem = "gives " + ScriptValues.Text(actual, true) + ", expected " + ScriptValues.Text(expected[i], true);
                }
                catch (ScriptException e)
                {
                    problem = e.Message;
                }
                if (problem != null) return Results(check, true, "read", false, "test " + (i + 1) + " of " + count + ", " + function + "(" + input.Substring(1, input.Length - 2) + "): " + problem);
            }
            return Results(check, true, "read", true, "right for all " + count + " hidden tests");
        }

        private static int Tests(string json, List<List<object?>> inputs, List<object?> expected)
        {
            using (JsonDocument document = JsonDocument.Parse(json))
            {
                foreach (JsonElement test in document.RootElement.EnumerateArray())
                {
                    inputs.Add(ScriptHost.Arguments(test.GetProperty("args").GetRawText()));
                    expected.Add(ScriptHost.Read(test.GetProperty("expected").GetRawText()));
                }
            }
            return inputs.Count;
        }

        private static List<CheckResult> Results(CheckSpec check, bool read, string why, bool passed, string evidence)
        {
            CheckResult reads = CheckResults.Make(check, check.Id + ".reads", read, "checker", why);
            reads.Required = false;
            return new List<CheckResult> { CheckResults.Make(check, passed, "checker", ResponseText.Evidence(evidence)), reads };
        }

        private static string Arg(CheckSpec check, string name)
        {
            string? value = null;
            if (check.Args == null || !check.Args.TryGetValue(name, out value) || String.IsNullOrWhiteSpace(value)) throw new GraderException("scriptTests check '" + check.Id + "' needs Args[\"" + name + "\"].");
            return value;
        }
    }
}
