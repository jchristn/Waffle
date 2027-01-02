namespace Waffle.Generators.Output
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;
    using Waffle.Cases;
    using Waffle.Generators.Computed;
    using Waffle.Generators.Output.Layout;
    using Waffle.Generators.Text;

    /// <summary>
    /// output.markdown.structure: a status report with required second-level headings in a given order and a table
    /// with given columns under one of them. Graded by constraints requiredHeading, headingOrder and tableColumns.
    /// </summary>
    public class MarkdownStructureGenerator : ICaseGenerator
    {
        private static readonly IReadOnlyList<string> _Headings = new List<string> { "Summary", "Progress", "Risks", "Next Steps", "Decisions", "Budget", "Timeline", "Open Questions" };
        private static readonly IReadOnlyList<string> _Columns = new List<string> { "Task", "Owner", "Status", "Due", "Notes", "Priority" };

        /// <inheritdoc />
        public string Name
        {
            get { return "outputMarkdown"; }
        }

        /// <inheritdoc />
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            int level = LevelKit.PickOrNone(context, 5);
            if (level > 1) return new List<CaseInstance> { OutlineCases.Make(context, level) };
            List<string> headings = context.Random.Sample(_Headings, context.Random.Range(3, 4));
            List<string> columns = context.Random.Sample(_Columns, 3);
            int tableUnder = context.Random.Next(headings.Count);
            string project = context.Random.Pick(WordBank.Places);
            project = Char.ToUpperInvariant(project[0]) + project.Substring(1) + " migration";

            string prompt = "Write a short status report for the " + project + " project in Markdown. Use exactly these second-level headings (##), in this order: "
                + String.Join(", ", headings) + ". Under " + headings[tableUnder] + ", include a table with exactly these columns, in this order: "
                + String.Join(", ", columns) + ". Keep each section to one or two sentences apart from the table.";
            string reference = Build(headings, columns, tableUnder, project);
            List<string> swapped = new List<string>(headings);
            string t = swapped[0];
            swapped[0] = swapped[1];
            swapped[1] = t;
            swapped.RemoveAt(swapped.Count - 1);
            List<string> flawCols = new List<string> { columns[1], columns[0], columns[2], "Comments" };
            string flawText = "# " + project + " " + OutputFlaws.EmDash + " status\n\n" + Build(swapped, flawCols, 0, project);

            CaseInstance c = CaseKit.Single(context, null, null, prompt, reference);
            c.Parameters["headings"] = CaseKit.I(headings.Count);
            CaseKit.Grader(c, "constraints",
                new CheckSpec { Id = "headings", Rule = "headingsExact", Number = 2, Values = headings },
                new CheckSpec { Id = "order", Rule = "headingOrder", Values = headings },
                new CheckSpec { Id = "table", Rule = "tableColumns", Values = columns });
            CaseKit.Flaw(CaseKit.Turn(c), OutputFlaws.Model, flawText);
            if (level > 0) c.Parameters[LevelKit.Parameter] = CaseKit.I(level);
            return new List<CaseInstance> { c };
        }

        private static string Build(List<string> headings, List<string> columns, int tableUnder, string project)
        {
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < headings.Count; i++)
            {
                sb.Append("## ").Append(headings[i]).Append("\n\n");
                sb.Append("This section covers ").Append(headings[i].ToLowerInvariant()).Append(" for the ").Append(project).Append(" project.\n\n");
                if (i == tableUnder)
                {
                    sb.Append("| ").Append(String.Join(" | ", columns)).Append(" |\n");
                    sb.Append("|").Append(String.Join("|", columns.Select(x => "---"))).Append("|\n");
                    sb.Append("| ").Append(String.Join(" | ", columns.Select(x => "value"))).Append(" |\n\n");
                }
            }
            return sb.ToString().TrimEnd() + "\n";
        }
    }
}
