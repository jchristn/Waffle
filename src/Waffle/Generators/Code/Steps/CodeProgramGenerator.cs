namespace Waffle.Generators.Code.Steps
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;
    using Waffle.Cases;
    using Waffle.Generators.Computed;
    using Waffle.Generators.Text;

    /// <summary>
    /// code.program: a small language of steps over tables with seeded operation names, a task and one example. The answer
    /// is a program; the stepProgram checker runs it over the example and eight hidden cases. A case is used only when
    /// the hidden cases catch every program with one slip. Known-flaw hint: a program with a slip that the example does
    /// not show.
    /// </summary>
    public class CodeProgramGenerator : ICaseGenerator
    {
        /// <summary>
        /// Hidden cases.
        /// </summary>
        public const int HiddenCases = 8;

        // Words without a meaning for tables, so that a name does not tell what the operation does.
        private static readonly string[] _Names = new string[] { "alder", "basil", "cobalt", "dune", "ember", "fjord", "garnet", "hazel", "indigo", "juniper", "kelp", "lotus", "maple", "nectar", "onyx", "poplar", "quartz", "raven", "sable", "topaz", "umber", "violet", "walnut", "zinc" };

        /// <inheritdoc />
        public string Name
        {
            get { return "codeProgram"; }
        }

        /// <inheritdoc />
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            int level = LevelKit.Pick(context, 5);
            int size = level < 4 ? 0 : 4;
            for (int attempt = 0; attempt < 40; attempt++)
            {
                StepDomain domain = context.Random.Pick(StepTasks.Domains);
                StepTask task = level > 1 ? StepChains.Build(context.Random, domain, level) : StepTasks.Build(context.Random, domain, context.Random.Next(StepTasks.Count));
                List<List<StepInstruction>> slips = task.Slips();
                List<StepCase>? hidden = Hidden(context, task, domain, slips, size);
                for (int draw = 0; hidden != null && draw < 200; draw++)
                {
                    StepCase example = Solve(task, domain, StepTasks.Tables(context.Random, domain, context.Random.Range(7 + size, 9 + size)));
                    List<List<StepInstruction>> unseen = slips.Where(s => Right(s, domain, example)).ToList();
                    if (example.Expected.Rows.Count < 2 || unseen.Count < 1) continue;
                    CaseInstance c = Build(context, domain, task, hidden.Prepend(example).ToList(), context.Random.Pick(unseen));
                    c.Parameters[LevelKit.Parameter] = CaseKit.I(level);
                    c.Parameters["steps"] = CaseKit.I(task.Steps.Count);
                    return new List<CaseInstance> { c };
                }
            }
            throw new InvalidOperationException("code.program: no suitable tables found.");
        }

        // An empty table, a single row, and larger tables that together catch every slip; null when they do not.
        private static List<StepCase>? Hidden(GeneratorContext context, StepTask task, StepDomain domain, List<List<StepInstruction>> slips, int size)
        {
            List<StepCase> ret = new List<StepCase> { Solve(task, domain, StepTasks.Tables(context.Random, domain, 0)), Solve(task, domain, StepTasks.Tables(context.Random, domain, 1)) };
            List<List<StepInstruction>> open = slips.Where(s => ret.All(c => Right(s, domain, c))).ToList();
            while (ret.Count < HiddenCases)
            {
                // Of several tables, the one that catches the most slips.
                StepCase? best = null;
                List<List<StepInstruction>> left = open;
                for (int draw = 0; draw < (open.Count > 0 ? 30 : 1); draw++)
                {
                    StepCase next = Solve(task, domain, StepTasks.Tables(context.Random, domain, context.Random.Range(9 + size, 16 + size)));
                    List<List<StepInstruction>> still = open.Where(s => Right(s, domain, next)).ToList();
                    if (best != null && still.Count >= left.Count) continue;
                    best = next;
                    left = still;
                }
                open = left;
                ret.Add(best!);
            }
            return open.Count < 1 ? ret : null;
        }

        private static StepCase Solve(StepTask task, StepDomain domain, List<StepTable> tables)
        {
            Dictionary<string, StepTable> named = new Dictionary<string, StepTable>(StringComparer.Ordinal) { { domain.Main, tables[0] }, { domain.Side, tables[1] } };
            StepCase ret = new StepCase(new StepProgramRunner(new StepLimits()).Run(task.Steps, named, domain.Main).Select(task.Columns));
            foreach (KeyValuePair<string, StepTable> t in named) ret.Tables[t.Key] = t.Value;
            return ret;
        }

        private static bool Right(List<StepInstruction> steps, StepDomain domain, StepCase test)
        {
            try
            {
                return test.Difference(new StepProgramRunner(new StepLimits()).Run(steps, test.Tables, domain.Main)) == null;
            }
            catch (StepProgramException)
            {
                return false;
            }
        }

        private static CaseInstance Build(GeneratorContext context, StepDomain domain, StepTask task, List<StepCase> cases, List<StepInstruction> slip)
        {
            StepKindEnum[] kinds = Enum.GetValues<StepKindEnum>();
            List<string> words = context.Random.Sample(_Names, kinds.Length);
            Dictionary<StepKindEnum, string> names = kinds.ToDictionary(k => k, k => words[(int)k]);
            StringBuilder sb = new StringBuilder();
            sb.Append("Write a program in a small language for tables. A program is a JSON array of steps. It starts with the table `").Append(domain.Main).Append("`, and each step works on the result of the step before. These are all the operations:\n\n");
            List<string> manual = new List<string>
            {
                Entry(names, StepKindEnum.Keep, "\"field\": \"a\", \"is\": \">=\", \"value\": 5", "keeps the rows whose column `a` meets the condition. `is` is one of `==` `!=` `<` `<=` `>` `>=`. To compare with another column of the same row, write `\"column\": \"b\"` in place of `\"value\"`."),
                Entry(names, StepKindEnum.Derive, "\"make\": \"c\", \"left\": \"a\", \"sign\": \"*\", \"right\": \"b\"", "adds the column `c`. `sign` is `+`, `-` or `*`. `left` and `right` are each a column name or a number."),
                Entry(names, StepKindEnum.Sort, "\"by\": \"a\", \"order\": \"up\"", "sorts the rows by the column `a`, `up` from low to high or `down` from high to low, texts by the alphabet. Rows with equal values keep the order they had."),
                Entry(names, StepKindEnum.Take, "\"count\": 3", "keeps the first 3 rows."),
                Entry(names, StepKindEnum.Group, "\"by\": \"a\", \"make\": \"c\", \"using\": \"sum\", \"of\": \"b\"", "makes one row for each value of `a`, in the order in which the values appear first. The rows have only the columns `a` and `c`. `using` is `sum`, `max`, `min` or `count`; `count` needs no `of`."),
                Entry(names, StepKindEnum.Join, "\"table\": \"t\", \"by\": \"a\"", "adds the columns of the row of table `t` that has the same value in column `a`. Rows without such a row in `t` are dropped.")
            };
            foreach (string entry in context.Random.Shuffle(manual)) sb.Append(entry);
            sb.Append("\nThe task: ").Append(task.Statement.Trim()).Append(" The result needs the columns ").Append(String.Join(" and ", task.Columns.Select(c => "`" + c + "`"))).Append(". Other columns are ignored; the order of the rows counts.\n");
            sb.Append("\nAn example. ").Append(domain.Main).Append(":\n```\n").Append(cases[0].Tables[domain.Main].ToText()).Append("```\n").Append(domain.Side).Append(":\n```\n").Append(cases[0].Tables[domain.Side].ToText()).Append("```\nResult:\n```\n").Append(cases[0].Expected.ToText()).Append("```\n");
            sb.Append("\nYour program will also be tested on other tables with the same columns, including an empty table `").Append(domain.Main).Append("`. End with the program as one JSON array in a code block.");

            CaseInstance c = CaseKit.Single(context, null, null, sb.ToString(), "```json\n" + StepInstruction.Write(task.Steps, names) + "\n```");
            c.Parameters["family"] = task.Family;
            CaseKit.Grader(c, "checker", CaseKit.Checker("program", StepProgramChecker.CheckerName, new Dictionary<string, string>(StringComparer.Ordinal)
            {
                { "names", String.Join(",", words) },
                { "start", domain.Main },
                { "cases", StepCaseFile.Write(cases) }
            }));
            CaseKit.Flaw(CaseKit.Turn(c), CodeGuesserHint.Name, "This gives the result of the example.\n```json\n" + StepInstruction.Write(slip, names) + "\n```");
            return c;
        }

        private static string Entry(Dictionary<StepKindEnum, string> names, StepKindEnum kind, string keys, string text)
        {
            return "- `{\"step\": \"" + names[kind] + "\", " + keys + "}` " + text + "\n";
        }
    }
}
