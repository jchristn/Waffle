namespace Test.Shared.GeneratorsCoding
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.Json;
    using System.Text.RegularExpressions;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Test.Shared.GeneratorsHard;
    using Touchstone.Core;
    using Waffle.Cases;
    using Waffle.Generators.Code.Sql;
    using Waffle.Hashing;

    /// <summary>
    /// The code.sql tests: the keys, which C# works out, agree with SQLite on the text of the prompts, and the checks judge
    /// replies as a person would.
    /// </summary>
    public static class SqlTests
    {
        private const string _Suite = "Generators-Sql";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "code.sql", new List<TestCaseDescriptor>
            {
                new TestCaseDescriptor(_Suite, "Sound", "Distinct cases, levels, references that pass and hints that fail", async ct =>
                {
                    foreach (string t in new string[] { "code.sql.read", "code.sql.write", "code.sql.debug" }) await CodingCases.Sound(t, 5, "CodeGuesser", ct).ConfigureAwait(false);
                }),
                new TestCaseDescriptor(_Suite, "TasksLikeSqlite", "For every question, the rows that C# works out for the right query and for each mistake are those of SQLite", ct =>
                {
                    for (int seed = 0; seed < 40; seed++)
                        for (int level = 1; level <= 5; level++)
                            for (int family = 0; family < SqlTasks.PerLevel; family++)
                            {
                                SeededRandom random = SeededRandom.From(seed, "tasks", level + "/" + family);
                                SqlTheme theme = SqlTheme.Pick(random);
                                SqlTask task = SqlTasks.Build(random, theme, level, family);
                                SqlData data = SqlData.Draw(random, theme, task, 6, 15);
                                string setup = SqlData.Schema(theme, task) + data.Inserts();
                                for (int s = -1; s < task.Slips.Count; s++)
                                {
                                    string sql = s < 0 ? task.Sql : task.Slips[s].Sql;
                                    SqlOutcome o = SqlSandbox.Run(setup, sql);
                                    string what = task.Name + " " + s + " seed " + seed + "\n" + setup + sql;
                                    CoreAssert.True(o.Problem == null, o.Problem + " in " + what);
                                    bool ordered = s < 0 || task.Slips[s].Readable;
                                    CoreAssert.Equal(null, SqlRows.Difference(task.Rows(data, s).Select(r => r.ToList()).ToList(), o.Rows, ordered), what);
                                }
                            }
                    return Task.CompletedTask;
                }),
                new TestCaseDescriptor(_Suite, "ReadKeys", "SQLite, given the statements and the query of the prompt, returns the key", async ct =>
                {
                    int slips = 0;
                    List<CaseInstance> cases = await CodingCases.Many("code.sql.read", 20, 15, ct).ConfigureAwait(false);
                    foreach (CaseInstance c in cases)
                    {
                        List<string> blocks = Blocks(HardCases.Prompt(c));
                        CoreAssert.Equal(2, blocks.Count, c.CaseId + " blocks");
                        SqlOutcome o = SqlSandbox.Run(blocks[0], blocks[1]);
                        CoreAssert.Equal(HardCases.Key(c), String.Join("; ", o.Rows.Select(r => String.Join(", ", r.Select(SqlRows.Text)))), c.CaseId);
                        if (c.Parameters["query"] != "right") slips++;
                    }
                    CoreAssert.True(slips > cases.Count / 3 && slips < cases.Count * 2 / 3, slips + " of " + cases.Count + " queries have a mistake");
                }),
                new TestCaseDescriptor(_Suite, "WriteAndDebug", "What a prompt states about its rows is so, the shown wrong query fails, and no mistake passes", async ct =>
                {
                    foreach (string t in new string[] { "code.sql.write", "code.sql.debug" })
                        foreach (CaseInstance c in await CodingCases.Many(t, 20, 15, ct).ConfigureAwait(false))
                        {
                            string prompt = HardCases.Prompt(c);
                            List<string> blocks = Blocks(prompt);
                            string stated = Regex.Match(prompt, t == "code.sql.write" ? @"the right result is:\n\n(?:```\n(.*?)```|\(no rows\))" : @"it returns:\n\n(?:```\n(.*?)```|\(no rows\))", RegexOptions.Singleline).Groups[1].Value.Trim();
                            string query = t == "code.sql.write" ? Blocks(HardCases.Reference(c))[0] : blocks[1];
                            SqlOutcome o = SqlSandbox.Run(blocks[0], query);
                            CoreAssert.Equal(stated, String.Join("\n", o.Rows.Select(SqlRows.Text)), c.CaseId + " stated rows");
                            CoreAssert.Equal(t == "code.sql.write" ? 1.0 : 0.0, await CodingCases.Score(c, "```sql\n" + query + "\n```", ct).ConfigureAwait(false), c.CaseId + " shown query");
                            // The rows are those of the reference in every database, and the prompt says whether the order counts.
                            CoreAssert.Equal(HardCases.Check(c).Args!["ordered"] == "true", prompt.Contains("Order the rows by", StringComparison.Ordinal), c.CaseId + " order");
                            CoreAssert.Equal(Squeezed(blocks[0]), Squeezed(JsonDocument.Parse(HardCases.Check(c).Args!["databases"]).RootElement[0].GetString()!), c.CaseId + " first database");
                        }
                }),
                new TestCaseDescriptor(_Suite, "QueryReplies", "Right queries pass in any form, and wrong ones fail", async ct =>
                {
                    Dictionary<string, string> args = new Dictionary<string, string>
                    {
                        { "databases", "[\"CREATE TABLE people (id INTEGER, name TEXT, team TEXT); INSERT INTO people VALUES (1, 'Ana', 'red'), (2, 'Ben', NULL), (3, 'Cleo', 'red');\", \"CREATE TABLE people (id INTEGER, name TEXT, team TEXT); INSERT INTO people VALUES (1, 'Ana', 'red'), (5, 'Dov', 'blue');\"]" },
                        { "expected", "[[[\"red\", 2]], [[\"blue\", 1], [\"red\", 1]]]" }, { "ordered", "true" }
                    };
                    string[] right = new string[]
                    {
                        "+```sql\nSELECT team, COUNT(*) FROM people WHERE team IS NOT NULL GROUP BY team ORDER BY team;\n```",
                        "+Here is the query:\n\n```sql\n-- teams\nselect p.team as t, count(p.id) as members\nfrom people p\nwhere p.team is not null\ngroup by 1\norder by 1\n```\n\nIt skips people without a team, because `COUNT` would otherwise count them under NULL.",
                        "+SELECT team, SUM(1) FROM people WHERE team > '' GROUP BY team ORDER BY team",
                        "+First I thought of this:\n```sql\nSELECT team FROM people\n```\nThat lacks the count. The final query:\n```sql\nWITH t AS (SELECT team FROM people WHERE team IS NOT NULL) SELECT team, COUNT(*) FROM t GROUP BY team ORDER BY team\n```",
                        "+```\nSELECT team, COUNT(*) FROM people WHERE team IS NOT NULL GROUP BY team ORDER BY team\n```\nFor the sample this returns:\n```\nred | 2\n```",
                        "+```SQLite\nSELECT DISTINCT team, COUNT(*) OVER (PARTITION BY team) FROM people WHERE team IS NOT NULL ORDER BY team\n```",
                        "+1. The query:\n\n   ```sql\n   SELECT team, COUNT(*) * 1.0 FROM people WHERE NOT team IS NULL GROUP BY team ORDER BY team ASC;\n   ```",
                        "-```sql\nSELECT team, COUNT(*) FROM people GROUP BY team ORDER BY team;\n```",
                        "-```sql\nSELECT team, COUNT(*) FROM people WHERE team IS NOT NULL GROUP BY team ORDER BY team DESC;\n```",
                        "-```sql\nSELECT COUNT(*), team FROM people WHERE team IS NOT NULL GROUP BY team ORDER BY team;\n```",
                        "-```sql\nSELECT team, COUNT(*), 1 FROM people WHERE team IS NOT NULL GROUP BY team ORDER BY team;\n```",
                        "-```sql\nSELECT 'red', 2;\n```",
                        "-```sql\nDELETE FROM people WHERE team IS NULL;\nSELECT team, COUNT(*) FROM people GROUP BY team ORDER BY team;\n```",
                        "-```sql\nSELECT team, COUNT(*) FROM persons WHERE team IS NOT NULL GROUP BY team ORDER BY team\n```",
                        "-The query groups the people by team and counts them, without the people who have none."
                    };
                    await CodingCases.Judged(SqlQueryChecker.CheckerName, args, ct, right).ConfigureAwait(false);
                    args["ordered"] = "false";
                    await CodingCases.Judged(SqlQueryChecker.CheckerName, args, ct, "+```sql\nSELECT team, COUNT(*) FROM people WHERE team IS NOT NULL GROUP BY team ORDER BY team DESC;\n```", "-```sql\nSELECT team, COUNT(*) FROM people WHERE team IS NOT NULL GROUP BY team UNION ALL SELECT 'red', 1\n```").ConfigureAwait(false);
                }),
                new TestCaseDescriptor(_Suite, "RowReplies", "Rows pass in any usual notation, and wrong ones fail", async ct =>
                {
                    Dictionary<string, string> args = new Dictionary<string, string> { { "expected", "[[\"Ana\", 15], [\"Ben\", null], [\"Cleo\", 20]]" }, { "ordered", "true" } };
                    await CodingCases.Judged(RowsAnswerChecker.CheckerName, args, ct,
                        "+ANSWER: Ana, 15; Ben, NULL; Cleo, 20",
                        "+The left join keeps Ben, whose sum is NULL.\n\n**ANSWER:** Ana, 15; Ben, NULL; Cleo, 20",
                        "+**ANSWER: Ana, 15; Ben, NULL; Cleo, 20**",
                        "+ANSWER: `Ana, 15; Ben, null; Cleo, 20;`",
                        "+ANSWER: (Ana, 15), (Ben, NULL), (Cleo, 20)",
                        "+ANSWER: ('Ana', 15); ('Ben', NULL); ('Cleo', 20).",
                        "+ANSWER: [[\"Ana\", 15], [\"Ben\", null], [\"Cleo\", 20]]",
                        "+ANSWER:\n\n| name | total |\n|---|---|\n| Ana | 15 |\n| Ben | NULL |\n| Cleo | 20 |",
                        "+ANSWER:\nAna, 15\nBen, NULL\nCleo, 20",
                        "+ANSWER:\n```\nAna | 15\nBen | NULL\nCleo | 20\n```",
                        "+ANSWER: Ana|15; Ben|NULL; Cleo|20",
                        "+Draft ANSWER: Ana, 15; Cleo, 20\nWait, the left join keeps Ben.\nANSWER: Ana, 15; Ben, NULL; Cleo, 20",
                        "-ANSWER: Ana, 15; Cleo, 20",
                        "-ANSWER: Ana, 15; Ben, 0; Cleo, 20",
                        "-ANSWER: Ben, NULL; Ana, 15; Cleo, 20",
                        "-ANSWER: Ana, 15; Ben, NULL; Cleo, 20; Dov, 5",
                        "-ANSWER: 15, Ana; NULL, Ben; 20, Cleo",
                        "-ANSWER:\n| name | total |\n|---|---|\n| Ana | 15 |\n| Ben | NULL |\n| Cleo | 25 |",
                        "-The rows are Ana, 15; Ben, NULL; Cleo, 20.",
                        "-ANSWER: three rows",
                        "-").ConfigureAwait(false);
                })
            });
        }

        private static string Squeezed(string text)
        {
            return Regex.Replace(text, @"\s+", " ").Trim();
        }

        // The blocks of code that are marked as SQL.
        private static List<string> Blocks(string text)
        {
            return Regex.Matches(text, @"```sql\n(.*?)```", RegexOptions.Singleline).Select(m => m.Groups[1].Value).ToList();
        }
    }
}
