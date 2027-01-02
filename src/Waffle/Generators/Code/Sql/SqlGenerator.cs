namespace Waffle.Generators.Code.Sql
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;
    using Waffle.Cases;
    using Waffle.Exceptions;
    using Waffle.Generators.Computed;
    using Waffle.Generators.Text;
    using Waffle.Hashing;

    /// <summary>
    /// The code.sql tests. Option ask is read (what does this query return), write (a query for a question) or debug (the
    /// repair of a wrong query). A query of the model runs on the rows of the prompt and on three databases that it does not
    /// see, and each usual mistake gives other rows in at least one of them. The expected rows are worked out in C#, without
    /// SQLite. Levels 1 to 5: one table; a join with groups; people without a match; missing values and the best row of each
    /// group; running sums, averages of sums, and gaps.
    /// </summary>
    public class SqlGenerator : ICaseGenerator
    {
        private const int _Hidden = 3;
        private const int _MostRows = 8;
        private static readonly int[][] _Sizes = new int[][] { new int[] { 4, 7 }, new int[] { 4, 8 }, new int[] { 5, 9 }, new int[] { 5, 10 }, new int[] { 5, 11 } };

        /// <inheritdoc />
        public string Name
        {
            get { return "codeSql"; }
        }

        /// <inheritdoc />
        /// <exception cref="SuiteValidationException">The option ask has an unknown value.</exception>
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            string ask = context.GetString("ask", "write");
            if (ask != "read" && ask != "write" && ask != "debug") throw new SuiteValidationException("Template '" + context.Template.Id + "' option ask must be read, write or debug (was '" + ask + "').");
            int level = LevelKit.Pick(context, _Sizes.Length);
            int family = LevelKit.Turn(context, SqlTasks.PerLevel);
            SeededRandom random = context.Random;
            for (int attempt = 0; attempt < 500; attempt++)
            {
                SqlTheme theme = SqlTheme.Pick(random);
                SqlTask task = SqlTasks.Build(random, theme, level, family);
                SqlData shown = SqlData.Draw(random, theme, task, _Sizes[level - 1][0], _Sizes[level - 1][1]);
                CaseInstance? c = ask == "read" ? Read(context, task, shown) : Query(context, task, shown, ask == "debug");
                if (c == null) continue;
                c.Parameters[LevelKit.Parameter] = CaseKit.I(level);
                c.Parameters["question"] = task.Name;
                return new List<CaseInstance> { c };
            }
            throw new InvalidOperationException(context.Template.Id + ": no rows found that tell right from wrong.");
        }

        private static CaseInstance? Read(GeneratorContext context, SqlTask task, SqlData shown)
        {
            List<int> readable = Enumerable.Range(0, task.Slips.Count).Where(i => task.Slips[i].Readable).ToList();
            // Half of the queries have a usual mistake, so that the result has to be worked out from the query.
            int query = context.Random.Next(2) == 0 ? -1 : context.Random.Pick(readable);
            List<object?[]> rows = task.Rows(shown, query);
            List<object?[]> lure = task.Rows(shown, query < 0 ? context.Random.Pick(readable) : -1);
            if (rows.Count < 2 || rows.Count > _MostRows || SqlRows.Json(rows) == SqlRows.Json(lure)) return null;
            StringBuilder sb = Opening(shown, task);
            sb.Append("\nWhat does this query return?\n\n```sql\n").Append(query < 0 ? task.Sql : task.Slips[query].Sql).Append("\n```\n\n");
            sb.Append("Work it out without running it. End with one line that gives the rows in the order in which the query returns them, with a comma between the values of a row, a semicolon between two rows, and NULL for a missing value, for example ANSWER: red, 7; blue, NULL");
            CaseInstance c = CaseKit.Single(context, null, null, sb.ToString(), Answer(rows));
            CaseKit.Grader(c, "checker", CaseKit.Checker("rows", RowsAnswerChecker.CheckerName, new Dictionary<string, string>(StringComparer.Ordinal) { { "expected", SqlRows.Json(rows) }, { "ordered", "true" } }));
            CaseKit.Flaw(CaseKit.Turn(c), CodeGuesserHint.Name, lure.Count < 1 ? "ANSWER: no rows" : Answer(lure));
            c.Parameters["query"] = query < 0 ? "right" : "slip-" + CaseKit.I(query);
            return c;
        }

        private static CaseInstance? Query(GeneratorContext context, SqlTask task, SqlData shown, bool debug)
        {
            bool ordered = context.Random.Next(3) > 0;
            List<int> slips = Enumerable.Range(0, task.Slips.Count).Where(i => ordered || !task.Slips[i].OrderOnly).ToList();
            List<object?[]> right = task.Rows(shown, -1);
            if (right.Count < 1 || right.Count > _MostRows) return null;
            List<SqlData> databases = new List<SqlData> { shown };
            for (int i = 0; i < _Hidden; i++) databases.Add(SqlData.Draw(context.Random, shown.Theme, task, 6, 14 + 2 * i));
            List<List<object?[]>> expected = databases.Select(d => task.Rows(d, -1)).ToList();
            if (expected.Skip(1).Any(r => r.Count < 1)) return null;
            // Each mistake shows in a database that the model does not see.
            if (slips.Any(s => Enumerable.Range(1, _Hidden).All(i => Same(expected[i], task.Rows(databases[i], s), ordered)))) return null;
            int slip = context.Random.Pick(slips);
            List<object?[]> wrong = task.Rows(shown, slip);
            if (debug && Same(right, wrong, ordered)) return null;

            StringBuilder sb = Opening(shown, task);
            sb.Append(debug ? "\nA query should return this:\n\n" : "\nWrite one query that returns this:\n\n").Append(task.Question).Append("\n\nColumns, in this order: ").Append(task.Columns).Append(". Their names do not matter.\n");
            sb.Append(ordered ? "Order the rows by " + task.Order + ".\n" : "The rows may come in any order.\n");
            if (debug)
            {
                sb.Append("\nThis query is wrong:\n\n```sql\n").Append(task.Slips[slip].Sql).Append("\n```\n\nFor the rows above it returns:\n\n").Append(Table(wrong));
                sb.Append("\nFind the mistake and write the query so that it is right for every content of the tables.");
            }
            else sb.Append("\nFor the rows above, the right result is:\n\n").Append(Table(right)).Append("\nThe query must be right for every content of the tables.");
            sb.Append(" It is run in SQLite ").Append("on other rows too. It must be a single statement that only reads, and it must not use the current date. End your reply with the complete query in one ```sql code block.");
            CaseInstance c = CaseKit.Single(context, null, null, sb.ToString(), "```sql\n" + task.Sql + "\n```");
            CaseKit.Grader(c, "checker", CaseKit.Checker("query", SqlQueryChecker.CheckerName, new Dictionary<string, string>(StringComparer.Ordinal)
            {
                { "databases", SqlRows.Json(databases.Select(d => SqlData.Schema(d.Theme, task) + d.Inserts())) },
                { "expected", "[" + String.Join(",", expected.Select(SqlRows.Json)) + "]" },
                { "ordered", ordered ? "true" : "false" }
            }));
            // The repair that changes another thing, or the usual mistake.
            int careless = debug && slips.Count > 1 ? slips.First(s => s != slip) : slip;
            CaseKit.Flaw(CaseKit.Turn(c), CodeGuesserHint.Name, "```sql\n" + task.Slips[careless].Sql + "\n```");
            c.Parameters["ordered"] = ordered ? "true" : "false";
            return c;
        }

        private static StringBuilder Opening(SqlData shown, SqlTask task)
        {
            return new StringBuilder("A SQLite database has these tables and rows:\n\n```sql\n").Append(SqlData.Schema(shown.Theme, task)).Append('\n').Append(shown.Inserts()).Append("```\n");
        }

        private static string Answer(List<object?[]> rows)
        {
            return "ANSWER: " + String.Join("; ", rows.Select(r => String.Join(", ", r.Select(SqlRows.Text))));
        }

        private static string Table(List<object?[]> rows)
        {
            return rows.Count < 1 ? "(no rows)\n" : "```\n" + String.Concat(rows.Select(r => SqlRows.Text(r) + "\n")) + "```\n";
        }

        private static bool Same(List<object?[]> a, List<object?[]> b, bool ordered)
        {
            return SqlRows.Difference(a.Select(r => r.ToList()).ToList(), b.Select(r => r.ToList()).ToList(), ordered) == null;
        }
    }
}
