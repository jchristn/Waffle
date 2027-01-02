namespace Waffle.Generators.Output.Layout
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text;
    using Waffle.Cases;
    using Waffle.Generators.Computed;
    using Waffle.Generators.Output.Data;
    using Waffle.Generators.Text;
    using Waffle.Hashing;

    /// <summary>
    /// output.markdown.structure from level 2: a report built from a list of tasks, with headings, tables, lists, boxes and
    /// code blocks that depend on the data.
    /// </summary>
    internal static class OutlineCases
    {
        private static readonly string[] _Names = new string[]
        {
            "Order new shelves", "Paint the hall", "Check the alarm", "Move the archive", "Print door signs", "Repair the lift", "Test the backup", "Write the handout", "Count the chairs", "Update the floor plan",
            "Clean the store room", "Replace the router", "Label the keys", "Book the movers", "Scan old files", "Install the blinds"
        };
        private static readonly string[] _Piped = new string[] { "Wire sockets A|B", "Fit door 2|3", "Sort files x|y" };
        private static readonly string[] _Queries = new string[] { "SELECT name, hours\nFROM tasks\nWHERE done = 0;", "SELECT owner, SUM(hours)\nFROM tasks\nGROUP BY owner;", "UPDATE tasks\nSET done = 1\nWHERE name = 'Paint the hall';" };

        internal static CaseInstance Make(GeneratorContext context, int level)
        {
            SeededRandom r = context.Random;
            int count = new int[] { 5, 7, 9, 12 }[level - 2];
            string project = r.Pick(WordBank.Places);
            project = Char.ToUpperInvariant(project[0]) + project.Substring(1) + " office move";
            List<string> names = r.Sample(_Names, count);
            if (level > 2) names[r.Next(count)] = r.Pick(_Piped);
            List<string> people = new List<string>();
            while (people.Count < (level < 4 ? 3 : level - 1))
            {
                string next = OutputKit.Person(r);
                if (!people.Any(x => x.Split(' ')[0] == next.Split(' ')[0])) people.Add(next);
            }
            List<DateOnly> days = r.Sample(Enumerable.Range(0, 80).ToList(), count).ConvertAll(d => new DateOnly(2026, 4, 1).AddDays(d));
            DateOnly today = new DateOnly(2026, 4, 1).AddDays(r.Range(25, 50));
            List<TaskRow> tasks = new List<TaskRow>();
            int start = r.Next(3);
            for (int i = 0; i < count; i++) tasks.Add(new TaskRow { Name = names[i], Owner = people[i < people.Count ? i : r.Next(people.Count)], Due = days[i], Hours = r.Range(1, 40), Done = (i + start) % 3 == 0 || r.Next(4) == 0 });

            List<string> rules = new List<string> { "The report starts with a first-level heading: " + project + "." };
            List<DataNode> blocks = new List<DataNode> { Heading(1, project) };
            if (level > 4)
            {
                rules.Add("After it comes one sentence of your own, and then a bullet list with a link to the section of each owner, in the order of these sections. The text of the link is the name. Its target is a hash sign and the name in small letters, with a hyphen for each space: [Zoe Hill](#zoe-hill).");
                blocks.Add(DataNode.Object().With("free", 1));
            }
            else
            {
                rules.Add("Then comes the second-level heading Summary with one sentence of your own.");
                blocks.Add(Heading(2, "Summary"));
                blocks.Add(DataNode.Object().With("free", 1));
            }
            if (level < 4)
            {
                rules.Add("Then comes the second-level heading Tasks with a table. Its columns are Task, Owner, Due and Hours, and it has one row for each task, " + (level < 3 ? "in the order of the data." : "the one that is due first at the top. A vertical bar in the name of a task must not end the cell, so write it as \\|."));
                blocks.Add(Heading(2, "Tasks"));
                IEnumerable<TaskRow> sorted = level < 3 ? tasks : tasks.OrderBy(t => t.Due);
                blocks.Add(Table(new string[] { "Task", "Owner", "Due", "Hours" }, sorted.Select(t => new string[] { t.Name, t.Owner, OutputKit.Iso(t.Due), CaseKit.I(t.Hours) })));
                blocks.Add(Heading(2, level < 3 ? "Open" : "Checklist"));
                if (level < 3)
                {
                    rules.Add("Last comes the second-level heading Open with a bullet list of the names of the tasks that are not done, in the order of the data.");
                    blocks.Add(List("list", tasks.Where(t => !t.Done).Select(t => t.Name)));
                }
                else
                {
                    rules.Add("Last comes the second-level heading Checklist with a Markdown task list: one line for each task in the order of the data, \"- [x] \" and the name when it is done and \"- [ ] \" and the name when it is not.");
                    blocks.Add(List("tasks", tasks.Select(t => (t.Done ? "x " : "- ") + t.Name)));
                }
            }
            else
            {
                List<string> owners = people.OrderBy(x => x, StringComparer.Ordinal).ToList();
                if (level > 4) blocks.Add(List("list", owners.Select(o => "[" + o + "](#" + o.ToLowerInvariant().Replace(' ', '-') + ")")));
                rules.Add("Then comes a second-level heading for each owner, in alphabetical order of their names. Below it, the third-level heading Open has a bullet list of the tasks that are not done, and the third-level heading Done one of those that are. Leave out a third-level heading that would have no tasks. The tasks keep the order of the data.");
                rules.Add("A bullet has the name of the task, a space, and the hours in round brackets: Paint the door (4 h)." + (level > 4 ? " The name is bold when the task is overdue: it is not done, and it was due before " + OutputKit.Iso(today) + ". Nothing else in the lists is bold." : ""));
                rules.Add("Then comes the second-level heading Hours with a table. Its columns are Owner, Open and Done. Each owner has one row with the sums of their hours, in alphabetical order, and the last row has Total and the sums of both columns. A sum of nothing is 0.");
                foreach (string owner in owners)
                {
                    blocks.Add(Heading(2, owner));
                    foreach (bool done in new bool[] { false, true })
                    {
                        List<TaskRow> mine = tasks.Where(t => t.Owner == owner && t.Done == done).ToList();
                        if (mine.Count < 1) continue;
                        blocks.Add(Heading(3, done ? "Done" : "Open"));
                        blocks.Add(List("list", mine.Select(t => (level > 4 && !done && t.Due < today ? "**" + t.Name + "**" : t.Name) + " (" + t.Hours + " h)")));
                    }
                }
                blocks.Add(Heading(2, "Hours"));
                blocks.Add(Table(new string[] { "Owner", "Open", "Done" }, owners.Append("Total").Select(o => new string[] { o, Sum(tasks, o, false), Sum(tasks, o, true) })));
                if (level > 4)
                {
                    string query = r.Pick(_Queries);
                    string when = r.Pick(people);
                    bool late = tasks.Any(t => t.Owner == when && !t.Done && t.Due < today);
                    rules.Add("Last comes the second-level heading Query with this query in a code block marked as sql, with its line breaks. If " + when + " has no overdue task, leave out this heading and the query.\n" + query);
                    if (late)
                    {
                        blocks.Add(Heading(2, "Query"));
                        blocks.Add(DataNode.Object().With("code", "sql").With("text", query));
                    }
                }
            }
            StringBuilder p = new StringBuilder("Write a report in Markdown from the data below. It has exactly these parts, in this order:\n");
            for (int i = 0; i < rules.Count; i++) p.Append(i + 1).Append(". ").Append(rules[i]).Append('\n');
            p.Append("\nDo not add other headings, lists or text.").Append(level > 3 ? "" : " Copy names and dates as they are.").Append(" Reply with the report only.\n\nData:\n");
            foreach (TaskRow t in tasks) p.Append("- ").Append(t.Name).Append("; owner ").Append(t.Owner).Append("; due ").Append(OutputKit.Iso(t.Due)).Append("; ").Append(t.Hours).Append(" hours; ").Append(t.Done ? "done" : "not done").Append('\n');

            CaseInstance c = CaseKit.Single(context, null, null, p.ToString().TrimEnd(), Write(blocks));
            c.Parameters[LevelKit.Parameter] = CaseKit.I(level);
            c.Parameters["tasks"] = CaseKit.I(count);
            CaseKit.Grader(c, "checker", CaseKit.Checker("report", MarkdownPlanChecker.CheckerName, new Dictionary<string, string>(StringComparer.Ordinal) { { "expected", DataNode.List(blocks).ToJson(false) } }));
            // Every heading one level off, and a greeting.
            string broken = String.Join("\n", Write(blocks).Split('\n').Select(l => l.StartsWith('#') ? "#" + l : l.StartsWith('|') ? l.Replace("| ", "| ~", StringComparison.Ordinal) : l));
            CaseKit.Flaw(CaseKit.Turn(c), OutputFlaws.Model, "Sure " + OutputFlaws.EmDash + " here" + OutputFlaws.Apostrophe + "s the report:\n\n" + broken);
            return c;
        }

        private static string Sum(List<TaskRow> tasks, string owner, bool done)
        {
            return tasks.Where(t => (t.Owner == owner || owner == "Total") && t.Done == done).Sum(t => t.Hours).ToString(CultureInfo.InvariantCulture);
        }

        private static DataNode Heading(int level, string text)
        {
            return DataNode.Object().With("h", level).With("text", text);
        }

        private static DataNode List(string kind, IEnumerable<string> items)
        {
            return DataNode.Object().With(kind, DataNode.Texts(items));
        }

        private static DataNode Table(string[] header, IEnumerable<string[]> rows)
        {
            return DataNode.Object().With("table", DataNode.List(rows.Prepend(header).Select(x => DataNode.Texts(x))));
        }

        private static string Write(List<DataNode> blocks)
        {
            StringBuilder sb = new StringBuilder();
            foreach (DataNode b in blocks)
            {
                DataNode v = b.Members[0].Value;
                switch (b.Members[0].Key)
                {
                    case "h": sb.Append('#', Int32.Parse(v.Value, CultureInfo.InvariantCulture)).Append(' ').Append(b.Members[1].Value.Value).Append("\n\n"); break;
                    case "free": sb.Append("This report shows where the work stands.\n\n"); break;
                    case "code": sb.Append("```").Append(v.Value).Append('\n').Append(b.Members[1].Value.Value).Append("\n```\n\n"); break;
                    case "table":
                        for (int i = 0; i < v.Items.Count; i++)
                        {
                            sb.Append("| ").Append(String.Join(" | ", v.Items[i].Items.Select(x => x.Value.Replace("|", "\\|", StringComparison.Ordinal)))).Append(" |\n");
                            if (i == 0) sb.Append('|').Append(String.Concat(v.Items[i].Items.Select(x => " --- |"))).Append('\n');
                        }
                        sb.Append('\n');
                        break;
                    default:
                        foreach (DataNode item in v.Items) sb.Append("- ").Append(b.Members[0].Key == "list" ? item.Value : (item.Value[0] == 'x' ? "[x]" : "[ ]") + item.Value.Substring(1)).Append('\n');
                        sb.Append('\n');
                        break;
                }
            }
            return sb.ToString().TrimEnd();
        }
    }
}
