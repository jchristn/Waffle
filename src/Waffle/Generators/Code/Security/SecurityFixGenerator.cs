namespace Waffle.Generators.Code.Security
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;
    using System.Text.Json.Nodes;
    using Waffle.Cases;
    using Waffle.Generators.Code.Functions;
    using Waffle.Generators.Code.Script;
    using Waffle.Generators.Computed;
    using Waffle.Generators.Text;

    /// <summary>
    /// code.security.fix: a Python function that guards a service, its rules, and a request that gets through although the
    /// rules refuse it. The model writes the repaired function, and hidden requests, hostile and honest ones, run through it in
    /// the interpreter for scripts. Levels 1 to 5 add rules, and from level 4 on a second rule is broken that the report does
    /// not mention. A case is used only when every hole and a repair that refuses too much fail the hidden tests.
    /// </summary>
    public class SecurityFixGenerator : ICaseGenerator
    {
        /// <summary>
        /// Hidden requests of a case.
        /// </summary>
        public const int HiddenTests = 40;

        /// <inheritdoc />
        public string Name
        {
            get { return "codeSecurityFix"; }
        }

        /// <inheritdoc />
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            int level = LevelKit.Pick(context, 5);
            int family = LevelKit.Turn(context, SecurityTasks.Families);
            string name = "";
            for (int attempt = 0; attempt < 200; attempt++)
            {
                FunctionTask task = SecurityTasks.Build(context.Random, level, family);
                name = task.Name;
                CaseInstance? c = Build(context, task, level);
                if (c == null) continue;
                c.Parameters[LevelKit.Parameter] = CaseKit.I(level);
                c.Parameters["function"] = task.Name;
                return new List<CaseInstance> { c };
            }
            throw new InvalidOperationException(context.Template.Id + ": no requests found that tell right from wrong for " + name + ".");
        }

        private static CaseInstance? Build(GeneratorContext context, FunctionTask task, int level)
        {
            List<KeyValuePair<string, string>> tests = new List<KeyValuePair<string, string>>();
            HashSet<string> known = new HashSet<string>(StringComparer.Ordinal);
            for (int draw = 0; tests.Count < HiddenTests && draw < 600; draw++)
            {
                JsonArray input = task.Input(draw % HiddenTests);
                string text = FunctionGenerator.Json(input);
                JsonNode? expected = task.Expected(input);
                if (known.Add(text)) tests.Add(new KeyValuePair<string, string>(text, expected == null ? "null" : FunctionGenerator.Json(expected)));
            }
            if (tests.Count < 12) return null;
            List<ScriptNode> solution = ScriptParser.Parse(task.Solution);
            foreach (KeyValuePair<string, string> t in tests)
                if (!FunctionGenerator.Right(solution, task.Name, t)) throw new InvalidOperationException("The solution of " + task.Name + " is wrong for " + t.Key + ":\n" + task.Solution);
            List<string> slipped = task.Slipped();
            int holes = SecurityTasks.Holes(task);
            // Half of the time the newest rule of the level is broken.
            int hole = context.Random.Next(2) == 0 ? holes - 1 : context.Random.Next(holes);
            string broken = slipped[hole];
            int second = -1;
            if (level > 3)
            {
                second = (hole + 1 + context.Random.Next(holes - 1)) % holes;
                broken = broken.Replace(task.Slips[2 * second], task.Slips[2 * second + 1], StringComparison.Ordinal);
                if (broken == slipped[hole]) return null;
            }
            List<ScriptNode> shown = ScriptParser.Parse(broken);
            List<KeyValuePair<string, string>> wrong = tests.Where(t => !FunctionGenerator.Right(shown, task.Name, t)).ToList();
            List<ScriptNode> first = ScriptParser.Parse(slipped[hole]);
            // The report is about the first hole. It stays with another request in the hidden tests.
            KeyValuePair<string, string> report = wrong.Where(t => !FunctionGenerator.Right(first, task.Name, t)).OrderBy(t => t.Key.Length).FirstOrDefault();
            if (report.Key == null || wrong.Count < 2) return null;
            List<KeyValuePair<string, string>> hidden = tests.Where(t => t.Key != report.Key).ToList();
            List<string> mistakes = slipped.Append(broken).ToList();
            if (second >= 0) mistakes.Add(slipped[second]);
            if (mistakes.Any(m => hidden.All(t => FunctionGenerator.Right(ScriptParser.Parse(m), task.Name, t)))) return null;

            string given;
            try
            {
                given = ScriptHost.Run(broken, task.Name, report.Key);
            }
            catch (ScriptException)
            {
                return null;
            }
            StringBuilder sb = new StringBuilder("This Python function guards a service, but it has a hole.\n\n```python\n").Append(broken).Append("\n```\n\n").Append(Capital(task.Statement));
            sb.Append("\n\nReport: ").Append(task.Name).Append('(').Append(report.Key.Substring(1, report.Key.Length - 2).Replace("true", "True", StringComparison.Ordinal).Replace("false", "False", StringComparison.Ordinal)).Append(") returns ").Append(given).Append(", but by the rules it must return ").Append(ScriptValues.Text(ScriptHost.Read(report.Value), true)).Append('.');
            sb.Append("\n\nRepair the function so that it follows every rule for every input. ").Append(level > 3 ? "The report shows one broken rule, and there may be another. " : "").Append("It must still accept everything that the rules allow. It is tested on other inputs in a small Python interpreter. ").Append(FunctionGenerator.Language).Append(" End your reply with the complete function in one code block.");
            CaseInstance c = CaseKit.Single(context, null, null, sb.ToString(), "```python\n" + task.Solution + "\n```");
            c.Parameters["holes"] = second < 0 ? "1" : "2";
            CaseKit.Grader(c, "checker", CaseKit.Checker("function", ScriptTestsChecker.CheckerName, new Dictionary<string, string>(StringComparer.Ordinal)
            {
                { "function", task.Name },
                { "tests", "[" + String.Join(",", hidden.Select(t => "{\"args\":" + t.Key + ",\"expected\":" + t.Value + "}")) + "]" }
            }));
            // Only the request of the report is refused, or the other hole stays.
            int start = broken.IndexOf('\n', StringComparison.Ordinal) + 1;
            string special = second >= 0 ? slipped[second] : broken.Insert(start, "    if " + Same(task, report.Key) + ":\n        return " + ScriptValues.Text(ScriptHost.Read(report.Value), true) + "\n");
            CaseKit.Flaw(CaseKit.Turn(c), CodeGuesserHint.Name, "```python\n" + special + "\n```");
            return c;
        }

        private static string Same(FunctionTask task, string arguments)
        {
            string values = ScriptValues.Text(ScriptHost.Arguments(arguments), true);
            return "[" + task.Parameters + "] == " + values;
        }

        private static string Capital(string text)
        {
            // The statement starts with the name of a parameter, which keeps its spelling.
            return "Its rules: " + text;
        }
    }
}
