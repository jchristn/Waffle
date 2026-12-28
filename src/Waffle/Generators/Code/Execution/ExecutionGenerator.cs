namespace Waffle.Generators.Code.Execution
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Cases;
    using Waffle.Generators.Code.Script;
    using Waffle.Generators.Computed;
    using Waffle.Generators.Text;
    using Waffle.Hashing;

    /// <summary>
    /// code.execution.output and code.execution.input: a Python program of one to seven small functions that pass a list
    /// on. Option ask is output (what does the call return) or input (which list makes the call return this one, where
    /// every list that does so is right). The interpreter for scripts computes the key. Levels 1 to 5 have more functions
    /// and longer lists.
    /// </summary>
    public class ExecutionGenerator : ICaseGenerator
    {
        private const int _MaxInput = 20;
        private static readonly int[][] _Output = new int[][] { new int[] { 1, 6 }, new int[] { 2, 9 }, new int[] { 4, 12 }, new int[] { 5, 14 }, new int[] { 7, 15 } };
        private static readonly int[][] _Input = new int[][] { new int[] { 1, 5 }, new int[] { 2, 5 }, new int[] { 2, 8 }, new int[] { 3, 8 }, new int[] { 4, 8 } };

        /// <inheritdoc />
        public string Name
        {
            get { return "codeExecution"; }
        }

        /// <inheritdoc />
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            bool input = context.GetString("ask", "output") == "input";
            int level = LevelKit.Pick(context, 5);
            int[] size = (input ? _Input : _Output)[level - 1];
            for (int attempt = 0; attempt < 500; attempt++)
            {
                List<int> stages = context.Random.Sample(Enumerable.Range(0, ExecutionStages.Count).ToList(), size[0]);
                List<string> names = Enumerable.Range(0, size[0]).Select(i => "step_" + "abcdefg"[i]).ToList();
                List<string> parts = stages.Select((s, i) => ExecutionStages.Source(context.Random, s, names[i])).ToList();
                string call = "xs";
                foreach (string n in names) call = n + "(" + call + ")";
                string source = String.Join("\n\n\n", parts) + "\n\n\ndef main(xs):\n    return " + call;
                List<int> numbers = Enumerable.Range(0, size[1]).Select(i => context.Random.Range(0, _MaxInput)).ToList();
                string? output = Run(source, numbers);
                if (output == null || output.Length > 120 || output == Json(numbers)) continue;
                if (input && Guesses(output, size[1]).Any(g => Run(source, g) == output)) continue;
                CaseInstance c = input ? Input(context, source, numbers, output, size[1]) : Output(context, source, numbers, output);
                c.Parameters[LevelKit.Parameter] = CaseKit.I(level);
                c.Parameters["functions"] = CaseKit.I(size[0]);
                c.Parameters["numbers"] = CaseKit.I(size[1]);
                return new List<CaseInstance> { c };
            }
            throw new InvalidOperationException(context.Template.Id + ": no program found.");
        }

        private static CaseInstance Output(GeneratorContext context, string source, List<int> numbers, string output)
        {
            string prompt = "Read this Python program:\n\n```python\n" + source + "\n```\n\nWhat does main(" + Json(numbers) + ") return? Work it out without running it, then give the list on a final line in the form ANSWER: [1, 2, 3], with your numbers.";
            CaseInstance c = CaseKit.Single(context, null, null, prompt, "ANSWER: " + output);
            CaseKit.Grader(c, "checker", CaseKit.Checker("output", ScriptInputChecker.CheckerName, new Dictionary<string, string>(StringComparer.Ordinal) { { "expected", output } }));
            // The last number of the list is off by one.
            List<int> wrong = Read(output);
            wrong[^1]++;
            CaseKit.Flaw(CaseKit.Turn(c), CodeGuesserHint.Name, "ANSWER: " + Json(wrong));
            return c;
        }

        private static CaseInstance Input(GeneratorContext context, string source, List<int> numbers, string output, int length)
        {
            string prompt = "Read this Python program:\n\n```python\n" + source + "\n```\n\nFind a list xs of exactly " + length + " whole numbers, each from 0 to " + _MaxInput + ", for which main(xs) returns " + output + ". If several lists do, any of them is right. Work it out without running the program, then give the list on a final line in the form ANSWER: [1, 2, 3], with your numbers.";
            CaseInstance c = CaseKit.Single(context, null, null, prompt, "ANSWER: " + Json(numbers));
            CaseKit.Grader(c, "checker", CaseKit.Checker("input", ScriptInputChecker.CheckerName, new Dictionary<string, string>(StringComparer.Ordinal)
            {
                { "source", source }, { "function", "main" }, { "length", CaseKit.I(length) }, { "min", "0" }, { "max", CaseKit.I(_MaxInput) }, { "output", output }
            }));
            CaseKit.Flaw(CaseKit.Turn(c), CodeGuesserHint.Name, "ANSWER: " + Json(Guesses(output, length)[0]));
            return c;
        }

        // Lists that somebody might try who has not read the program.
        private static List<List<int>> Guesses(string output, int length)
        {
            List<int> given = Read(output).Select(n => Math.Clamp(n, 0, _MaxInput)).Concat(Enumerable.Repeat(0, length)).Take(length).ToList();
            return new List<List<int>> { given, Enumerable.Reverse(given).ToList(), given.OrderBy(n => n).ToList(), Enumerable.Repeat(0, length).ToList(), Enumerable.Range(1, length).ToList() };
        }

        private static string? Run(string source, List<int> numbers)
        {
            try
            {
                string ret = ScriptHost.Run(source, "main", "[" + Json(numbers) + "]");
                return Read(ret).Count > 2 && Read(ret).All(n => n >= 0 && n < 1000) ? ret : null;
            }
            catch (ScriptException)
            {
                return null;
            }
        }

        private static List<int> Read(string list)
        {
            return list.Trim('[', ']').Split(',', StringSplitOptions.RemoveEmptyEntries).Select(n => (int)Int64.Parse(n.Trim(), System.Globalization.CultureInfo.InvariantCulture)).ToList();
        }

        private static string Json(List<int> numbers)
        {
            return "[" + String.Join(", ", numbers) + "]";
        }
    }
}
