namespace Waffle.Generators.Review.Fix
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.Json;
    using Waffle.Cases;
    using Waffle.Exceptions;
    using Waffle.Generators.Code.Edits;
    using Waffle.Generators.Code.Script;
    using Waffle.Generators.Computed;
    using Waffle.Graders;

    /// <summary>
    /// patchTests: a review with a verdict line and, for a change with a defect, edit blocks that repair it. The blocks are
    /// applied to the file, and its functions run over hidden inputs in the interpreter for scripts. Args: path and content
    /// of the file, defective (true or false), approve and reject (the words of the verdict), open, middle and close (the
    /// markers), and tests, a JSON object of function name to an array of {"args": [...], "expected": ...}. Results:
    /// &lt;id&gt;.verdict (the verdict is right) and &lt;id&gt;.patch (with a defect: the blocks fit and every function gives
    /// the expected results; without one: there is no block). Thread safe (stateless).
    /// </summary>
    public class PatchTestsChecker : ICaseChecker
    {
        /// <summary>
        /// Checker name.
        /// </summary>
        public const string CheckerName = "patchTests";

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
            string approve = Arg(check, "approve");
            string reject = Arg(check, "reject");
            string state = Arg(check, "defective");
            if (state != "true" && state != "false") throw new GraderException("patchTests check '" + check.Id + "' needs true or false in Args[\"defective\"].");
            bool defective = state == "true";
            EditBlockFormat format;
            try
            {
                format = new EditBlockFormat(Arg(check, "open"), Arg(check, "middle"), Arg(check, "close"));
            }
            catch (ArgumentException e)
            {
                throw new GraderException("patchTests check '" + check.Id + "' has unusable markers: " + e.Message, e);
            }

            string? said = AnswerReader.Find(context.Response, "VERDICT");
            List<string> named = said == null ? new List<string>() : AnswerReader.Named(said, new List<string> { approve, reject }).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            string wanted = defective ? reject : approve;
            bool right = named.Count == 1 && String.Equals(named[0], wanted, StringComparison.OrdinalIgnoreCase);
            CheckResult verdict = CheckResults.Make(check, check.Id + ".verdict", right, "checker", said == null ? "no VERDICT line" : "verdict \"" + ResponseText.Evidence(said) + "\"" + (right ? "" : ", expected " + wanted));

            string? problem;
            if (context.Response.Length > EditBlocksChecker.MaxResponse) problem = "the response is longer than " + EditBlocksChecker.MaxResponse + " characters";
            else
            {
                List<string> lines = ResponseText.Lines(context.Response);
                // A refusal has no edit either, and earns nothing for it.
                if (!defective && named.Count != 1) problem = "no verdict, so leaving the code alone does not count";
                else if (defective) problem = Patched(check, format.Read(lines));
                else problem = lines.Any(l => l.Trim() == format.Open || l.Trim().StartsWith(format.Open + " ", StringComparison.Ordinal)) ? "it changes code that is right" : null;
            }
            CheckResult patch = CheckResults.Make(check, check.Id + ".patch", problem == null, "checker", ResponseText.Evidence(problem ?? (defective ? "the repaired functions pass every hidden test" : "no edit, as it should be")));
            return new List<CheckResult> { verdict, patch };
        }

        // Applies the edits and runs the tests. Null when all is well.
        private static string? Patched(CheckSpec check, FileEditReply reply)
        {
            string path = Arg(check, "path");
            List<string> file = ResponseText.Lines(Arg(check, "content"));
            List<KeyValuePair<string, List<KeyValuePair<string, string>>>> tests = Tests(check);
            if (reply.Problem != null) return reply.Problem;
            for (int i = 0; i < reply.Edits.Count; i++)
            {
                FileEdit e = reply.Edits[i];
                if (!ReviewMatcher.SameFile(e.Path, path)) return "edit " + (i + 1) + ": no file " + e.Path;
                List<int> places = EditBlocksChecker.Places(file, e.Find);
                if (places.Count != 1) return "edit " + (i + 1) + ": the lines to find are in the file " + places.Count + " times";
                file.RemoveRange(places[0], e.Find.Count);
                file.InsertRange(places[0], e.Replace);
            }
            List<ScriptNode> program;
            try
            {
                program = ScriptParser.Parse(String.Join("\n", file));
            }
            catch (ScriptException e)
            {
                return "the file cannot be read after the edits: " + e.Message;
            }
            foreach (KeyValuePair<string, List<KeyValuePair<string, string>>> f in tests)
                foreach (KeyValuePair<string, string> t in f.Value)
                {
                    List<object?> input = ScriptHost.Arguments(t.Key);
                    string shown = ScriptValues.Text(input, true);
                    string call = f.Key + "(" + shown.Substring(1, shown.Length - 2) + ")";
                    try
                    {
                        object? actual = ScriptHost.Call(program, f.Key, input);
                        object? expected = ScriptHost.Read(t.Value);
                        if (!ScriptValues.Matches(expected, actual)) return call + " gives " + ScriptValues.Text(actual, true) + ", expected " + ScriptValues.Text(expected, true);
                    }
                    catch (ScriptException e)
                    {
                        return call + ": " + e.Message;
                    }
                }
            return null;
        }

        private static List<KeyValuePair<string, List<KeyValuePair<string, string>>>> Tests(CheckSpec check)
        {
            List<KeyValuePair<string, List<KeyValuePair<string, string>>>> ret = new List<KeyValuePair<string, List<KeyValuePair<string, string>>>>();
            try
            {
                using (JsonDocument d = JsonDocument.Parse(Arg(check, "tests")))
                {
                    foreach (JsonProperty f in d.RootElement.EnumerateObject())
                        ret.Add(new KeyValuePair<string, List<KeyValuePair<string, string>>>(f.Name, f.Value.EnumerateArray().Select(t => new KeyValuePair<string, string>(t.GetProperty("args").GetRawText(), t.GetProperty("expected").GetRawText())).ToList()));
                }
            }
            catch (Exception e) when (e is JsonException || e is KeyNotFoundException || e is InvalidOperationException)
            {
                throw new GraderException("patchTests check '" + check.Id + "' has invalid tests: " + e.Message, e);
            }
            if (ret.Count < 1 || ret.Any(f => f.Value.Count < 1)) throw new GraderException("patchTests check '" + check.Id + "' needs at least one test for each function.");
            return ret;
        }

        private static string Arg(CheckSpec check, string name)
        {
            string? value = null;
            if (check.Args == null || !check.Args.TryGetValue(name, out value) || String.IsNullOrWhiteSpace(value)) throw new GraderException("patchTests check '" + check.Id + "' needs Args[\"" + name + "\"].");
            return value;
        }
    }
}
