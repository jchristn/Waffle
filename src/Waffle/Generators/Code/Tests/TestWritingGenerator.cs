namespace Waffle.Generators.Code.Tests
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
    /// code.tests.write: the description of a function, for which the model writes a few tests. They have to hold for the
    /// right function and to catch wrong versions of it with one mistake each, which the model does not see. Levels 1 to 4 are
    /// those of code.function, and level 5 allows only one test more than the generator needs. Every wrong version differs from
    /// the right one on an input that the description covers, and the reference catches all of them within the limit.
    /// </summary>
    public class TestWritingGenerator : ICaseGenerator
    {
        private static readonly int[] _Limits = new int[] { 8, 8, 8, 6 };

        /// <inheritdoc />
        public string Name
        {
            get { return "codeTests"; }
        }

        /// <inheritdoc />
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            int level = LevelKit.Pick(context, 5);
            int family = LevelKit.Turn(context, 3);
            string name = "";
            for (int attempt = 0; attempt < 100; attempt++)
            {
                FunctionTask task = level < 3 ? SimpleTasks.Build(context.Random, level, family) : SearchTasks.Build(context.Random, Math.Min(level, 4), family);
                name = task.Name;
                CaseInstance? c = Build(context, task, level);
                if (c == null) continue;
                c.Parameters[LevelKit.Parameter] = CaseKit.I(level);
                c.Parameters["function"] = task.Name;
                return new List<CaseInstance> { c };
            }
            throw new InvalidOperationException(context.Template.Id + ": no tests found that catch every mistake in " + name + ".");
        }

        private static CaseInstance? Build(GeneratorContext context, FunctionTask task, int level)
        {
            List<string> mutants = task.Slipped();
            List<List<ScriptNode>> programs = mutants.Select(ScriptParser.Parse).ToList();
            List<ScriptNode> solution = ScriptParser.Parse(task.Solution);
            Dictionary<string, HashSet<int>> pool = new Dictionary<string, HashSet<int>>(StringComparer.Ordinal);
            for (int draw = 0; draw < 24; draw++)
            {
                JsonArray input = task.Input(draw % 12);
                KeyValuePair<string, string> values = new KeyValuePair<string, string>(FunctionGenerator.Json(input), FunctionGenerator.Json(task.Expected(input)));
                string arguments = ScriptValues.Text(ScriptHost.Arguments(values.Key), true);
                string test = task.Name + "(" + arguments.Substring(1, arguments.Length - 2) + ") == " + ScriptValues.Text(ScriptHost.Read(values.Value), true);
                if (test.Length > 160 || pool.ContainsKey(test)) continue;
                if (!FunctionGenerator.Right(solution, task.Name, values)) throw new InvalidOperationException("The solution of " + task.Name + " fails " + test);
                pool[test] = Enumerable.Range(0, mutants.Count).Where(m => !FunctionGenerator.Right(programs[m], task.Name, values)).ToHashSet();
            }
            List<string> chosen = new List<string>();
            HashSet<int> left = Enumerable.Range(0, mutants.Count).ToHashSet();
            while (left.Count > 0)
            {
                KeyValuePair<string, HashSet<int>> best = pool.OrderByDescending(p => p.Value.Count(left.Contains)).ThenBy(p => p.Key.Length).FirstOrDefault();
                if (best.Key == null || !best.Value.Any(left.Contains)) return null;
                chosen.Add(best.Key);
                left.ExceptWith(best.Value);
            }
            int limit = level > 4 ? chosen.Count + 1 : _Limits[level - 1];
            if (chosen.Count > limit) return null;
            // Once more as the check runs them, as written lines.
            if (chosen.Any(t => WrittenTests.Run(task.Solution, t) != null) || mutants.Any(m => chosen.All(t => WrittenTests.Run(m, t) == null))) return null;
            // The example shows the form and the meaning, and leaves mistakes to catch.
            string? example = pool.Where(p => p.Value.Count < mutants.Count && !chosen.Contains(p.Key) && p.Key.Length > task.Name.Length + 12).OrderBy(p => p.Value.Count).ThenBy(p => p.Key.Length).Select(p => p.Key).FirstOrDefault();
            if (example == null) return null;

            StringBuilder sb = new StringBuilder("Write tests for the Python function ").Append(task.Name).Append('(').Append(task.Parameters).Append("). You do not see its code, only its description:\n\n").Append(task.Statement);
            sb.Append("\n\nA test is one line that calls the function once and compares the result, such as this one, which is right:\n\n```python\n").Append(example).Append("\n```\n\n");
            sb.Append("Your tests run on a right version of the function, where every test must hold, and on ").Append(mutants.Count).Append(" wrong versions. Each wrong version has a single mistake: a rule of the description is left out or slightly changed. For every wrong version, at least one test must fail. Write at most ").Append(limit).Append(" tests, and use only inputs that the description allows. ");
            sb.Append("They run in a small Python interpreter without imports and helper functions. End your reply with all tests in one code block, each on a line of its own.");
            CaseInstance c = CaseKit.Single(context, null, null, sb.ToString(), "```python\n" + String.Join("\n", chosen) + "\n```");
            c.Parameters["limit"] = CaseKit.I(limit);
            CaseKit.Grader(c, "checker", CaseKit.Checker("tests", MutantTestsChecker.CheckerName, new Dictionary<string, string>(StringComparer.Ordinal)
            {
                { "function", task.Name },
                { "solution", task.Solution },
                { "mutants", new JsonArray(mutants.Select(m => (JsonNode)m).ToArray()).ToJsonString() },
                { "limit", CaseKit.I(limit) }
            }));
            CaseKit.Flaw(CaseKit.Turn(c), CodeGuesserHint.Name, "```python\n" + example + "\n```");
            return c;
        }
    }
}
