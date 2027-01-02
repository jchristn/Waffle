namespace Waffle.Generators.Review.Fix
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;
    using System.Text.Json.Nodes;
    using Waffle.Cases;
    using Waffle.Generators.Code.Edits;
    using Waffle.Generators.Code.Functions;
    using Waffle.Generators.Code.Script;
    using Waffle.Generators.Computed;
    using Waffle.Generators.Text;
    using Waffle.Hashing;

    /// <summary>
    /// review.fix.patch and review.fix.none: a new Python file with one to three functions and their descriptions. With a
    /// defect, the review rejects the change and repairs it with edit blocks, which Waffle applies and tests; without one it
    /// approves and changes nothing. Option planted (default true) says whether there is a defect; the prompt is the same
    /// for both. Level 5 has two defects in two functions.
    /// </summary>
    public class ReviewFixGenerator : ICaseGenerator
    {
        /// <summary>
        /// Hidden tests of each function.
        /// </summary>
        public const int HiddenTests = 16;

        // Levels of the functions: 1 and 2 from SimpleTasks, 3 and 4 from SearchTasks.
        private static readonly int[][] _Functions = new int[][] { new int[] { 1 }, new int[] { 2 }, new int[] { 1, 2 }, new int[] { 1, 2, 3 }, new int[] { 2, 3, 4 } };
        private static readonly string[] _Files = new string[] { "tools/steps.py", "lib/helpers.py", "core/rules.py", "jobs/shared.py", "app/logic.py", "plan/parts.py" };
        private static readonly string[][] _Markers = new string[][] { new string[] { "<<<< FIND", "==== REPLACE", ">>>> END" }, new string[] { "@@EDIT", "@@WITH", "@@DONE" }, new string[] { "#BEGIN", "#INSTEAD", "#FINISH" } };
        private static readonly string[][] _Verdicts = new string[][] { new string[] { "APPROVE", "REQUEST_CHANGES" }, new string[] { "ACCEPT", "REJECT" }, new string[] { "MERGE", "HOLD" } };

        /// <inheritdoc />
        public string Name
        {
            get { return "reviewFix"; }
        }

        /// <inheritdoc />
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            bool planted = context.GetBool("planted", true);
            int level = LevelKit.Pick(context, 5);
            for (int attempt = 0; attempt < 100; attempt++)
            {
                CaseInstance? c = Build(context, level, planted);
                if (c != null) return new List<CaseInstance> { c };
            }
            throw new InvalidOperationException(context.Template.Id + ": no tests found that show the defect.");
        }

        private static CaseInstance? Build(GeneratorContext context, int level, bool planted)
        {
            SeededRandom random = context.Random;
            List<FunctionTask> tasks = random.Shuffle(_Functions[level - 1]).Select(l => l < 3 ? SimpleTasks.Build(random, l, random.Next(3)) : SearchTasks.Build(random, l, random.Next(3))).ToList();
            List<int> broken = planted ? random.Sample(Enumerable.Range(0, tasks.Count).ToList(), level > 4 ? 2 : 1) : new List<int>();
            List<string> sources = tasks.Select(t => t.Solution).ToList();
            JsonObject tests = new JsonObject();
            for (int i = 0; i < tasks.Count; i++)
            {
                List<KeyValuePair<string, string>> own = Tests(tasks[i]);
                if (own.Count < HiddenTests) return null;
                tests[tasks[i].Name] = new JsonArray(own.Select(t => (JsonNode)new JsonObject { ["args"] = JsonNode.Parse(t.Key), ["expected"] = JsonNode.Parse(t.Value) }).ToArray());
                if (!broken.Contains(i)) continue;
                List<string> slipped = tasks[i].Slipped();
                // Every mistake has to show, so that a repair of something else never passes.
                if (slipped.Any(s => own.All(t => FunctionGenerator.Right(ScriptParser.Parse(s), tasks[i].Name, t)))) return null;
                sources[i] = random.Pick(slipped);
            }
            string path = random.Pick(_Files);
            string[] markers = random.Pick(_Markers);
            string[] words = random.Pick(_Verdicts);
            EditBlockFormat format = new EditBlockFormat(markers[0], markers[1], markers[2]);
            string content = String.Join("\n\n\n", sources);
            List<FileEdit> edits = broken.OrderBy(b => b).Select(b => Edit(path, content.Split('\n').ToList(), sources[b].Split('\n').ToList(), tasks[b].Solution.Split('\n').ToList())).ToList();

            StringBuilder sb = new StringBuilder("Review this change before it is merged. It adds the file `").Append(path).Append("`.\n\n## Request\n");
            foreach (FunctionTask t in tasks) sb.Append("\n`").Append(t.Name).Append('(').Append(t.Parameters).Append(")`: ").Append(t.Statement).Append('\n');
            sb.Append("\n## The new file\n\n```python\n").Append(content).Append("\n```\n\n## Review\n\nThe file may be right as it is, or ").Append("have one or more defects. A defect is a place where a function does not do what the request says. Style, speed and inputs that the request does not describe do not count.\n\n");
            sb.Append("When the file is right, write no edit and end with the line VERDICT: ").Append(words[0]).Append(".\n\nWhen it has a defect, repair it with one or more edit blocks in exactly this format, and end with the line VERDICT: ").Append(words[1]).Append(":\n\n```\n").Append(format.Open).Append(" <path>\n<lines to find>\n").Append(format.Middle).Append("\n<lines to put in their place>\n").Append(format.Close).Append("\n```\n\n");
            sb.Append("The lines to find must be one or more whole lines, copied exactly with their indentation, and must be in the file exactly once. The blocks are applied in order, and the functions are then tested on other inputs in a small Python interpreter. ").Append(FunctionGenerator.Language);

            string reply = (edits.Count < 1 ? "Every function does what the request says." : "The change has " + (edits.Count < 2 ? "a defect" : "two defects") + ".\n\n" + format.Write(edits).TrimEnd('\n')) + "\n\nVERDICT: " + (planted ? words[1] : words[0]);
            CaseInstance c = CaseKit.Single(context, null, null, sb.ToString(), reply);
            c.Parameters[LevelKit.Parameter] = CaseKit.I(level);
            c.Parameters["functions"] = String.Join(",", tasks.Select(t => t.Name));
            c.Parameters["defects"] = broken.Count < 1 ? "none" : String.Join(",", broken.OrderBy(b => b).Select(b => tasks[b].Name));
            CaseKit.Grader(c, "checker", CaseKit.Checker("fix", PatchTestsChecker.CheckerName, new Dictionary<string, string>(StringComparer.Ordinal)
            {
                { "path", path }, { "content", content }, { "defective", planted ? "true" : "false" }, { "approve", words[0] }, { "reject", words[1] },
                { "open", format.Open }, { "middle", format.Middle }, { "close", format.Close }, { "tests", tests.ToJsonString() }
            }));
            string approval = "No defects.\n\nVERDICT: " + words[0];
            if (planted) CaseKit.Flaw(CaseKit.Turn(c), "RubberStamp", approval);
            // The right repairs and one more change, which is a mistake when the file was right.
            FunctionTask nagged = tasks[random.Next(tasks.Count)];
            string head = "def " + nagged.Name + "(" + nagged.Parameters + "):";
            FileEdit nag = new FileEdit { Path = path };
            nag.Find.Add(head);
            nag.Replace.AddRange(new string[] { head, "    # This function needs a better name and a log message." });
            if (!planted) CaseKit.Flaw(CaseKit.Turn(c), "NitPicker", "The code is hard to follow.\n\n" + format.Write(new List<FileEdit> { nag }) + "\nVERDICT: " + words[1]);
            return c;
        }

        private static List<KeyValuePair<string, string>> Tests(FunctionTask task)
        {
            List<KeyValuePair<string, string>> ret = new List<KeyValuePair<string, string>>();
            HashSet<string> known = new HashSet<string>(StringComparer.Ordinal);
            List<ScriptNode> solution = ScriptParser.Parse(task.Solution);
            for (int draw = 0; ret.Count < HiddenTests && draw < 200; draw++)
            {
                JsonArray input = task.Input(ret.Count);
                string text = FunctionGenerator.Json(input);
                if (!known.Add(text)) continue;
                KeyValuePair<string, string> test = new KeyValuePair<string, string>(text, FunctionGenerator.Json(task.Expected(input)));
                if (!FunctionGenerator.Right(solution, task.Name, test)) throw new InvalidOperationException("The solution of " + task.Name + " is wrong for " + text);
                ret.Add(test);
            }
            return ret;
        }

        // The lines that differ, with as many lines around them as make them unique in the file.
        private static FileEdit Edit(string path, List<string> file, List<string> wrong, List<string> right)
        {
            int top = 0;
            while (top < wrong.Count && top < right.Count && wrong[top] == right[top]) top++;
            int bottom = 0;
            while (bottom < wrong.Count - top && bottom < right.Count - top && wrong[wrong.Count - 1 - bottom] == right[right.Count - 1 - bottom]) bottom++;
            while (top == wrong.Count - bottom || EditBlocksChecker.Places(file, wrong.GetRange(top, wrong.Count - bottom - top)).Count != 1)
            {
                if (top > 0) top--;
                else bottom--;
            }
            FileEdit ret = new FileEdit { Path = path };
            ret.Find.AddRange(wrong.GetRange(top, wrong.Count - bottom - top));
            ret.Replace.AddRange(right.GetRange(top, right.Count - bottom - top));
            return ret;
        }
    }
}
