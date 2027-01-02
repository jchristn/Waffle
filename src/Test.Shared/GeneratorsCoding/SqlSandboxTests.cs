namespace Test.Shared.GeneratorsCoding
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics;
    using System.Globalization;
    using System.IO;
    using System.Linq;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Touchstone.Core;
    using Waffle;
    using Waffle.Execution;
    using Waffle.Generators.Code.Sql;

    /// <summary>
    /// The place where queries of models run: they can read the tables of their test and nothing else, and every one of them
    /// ends.
    /// </summary>
    public static class SqlSandboxTests
    {
        private const string _Suite = "Generators-SqlSandbox";
        private const string _Setup = "CREATE TABLE people (id INTEGER PRIMARY KEY, name TEXT NOT NULL, team TEXT); INSERT INTO people VALUES (1, 'Ana', 'red'), (2, 'Ben', NULL), (3, 'Cleo', 'blue'), (4, 'Dov', 'red');";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Queries in memory", new List<TestCaseDescriptor>
            {
                new TestCaseDescriptor(_Suite, "Needed", "Only the tests whose grading runs a query need the library of SQLite, and it is here", async ct =>
                {
                    CoreAssert.True(SqlSandbox.Available, "SQLite is here");
                    EvaluationPlan plan = await new WaffleEvaluator().PlanAsync(new EvaluationRequest { Dimensions = new List<string> { "code", "review" } }, ct).ConfigureAwait(false);
                    List<string> needed = plan.Cases.Where(c => CaseApplicability.RunsQueries(c.Case)).Select(c => c.Case.TemplateId).Distinct(StringComparer.Ordinal).OrderBy(t => t, StringComparer.Ordinal).ToList();
                    CoreAssert.Equal("code.sql.debug,code.sql.write", String.Join(",", needed), "templates");
                    CoreAssert.True(plan.Cases.All(c => c.Applicable), "all are applicable here");
                }),
                Case("Reads", "Queries of every usual form give their rows", () =>
                {
                    CoreAssert.True(SqlSandbox.Version.StartsWith("3.", StringComparison.Ordinal), SqlSandbox.Version);
                    Gives("SELECT name FROM people ORDER BY id", "Ana/Ben/Cleo/Dov");
                    Gives("SELECT team, COUNT(*) FROM people GROUP BY team ORDER BY team;", "NULL,1/blue,1/red,2");
                    Gives("-- a comment\n/* and one more */ SELECT 1 -- at the end\n;\n-- bye", "1");
                    Gives(";;SELECT 2;;  ; /* x */", "2");
                    Gives("WITH RECURSIVE n(i) AS (SELECT 1 UNION ALL SELECT i + 1 FROM n WHERE i < 5) SELECT SUM(i) FROM n", "15");
                    Gives("SELECT name, ROW_NUMBER() OVER (PARTITION BY team ORDER BY name DESC) AS r FROM people ORDER BY name", "Ana,2/Ben,1/Cleo,1/Dov,1");
                    Gives("SELECT p.name FROM people p LEFT JOIN people q ON p.team = q.team AND p.id <> q.id WHERE q.id IS NULL ORDER BY 1", "Ben/Cleo");
                    Gives("VALUES (1, 'a'), (2, 'b')", "1,a/2,b");
                    Gives("SELECT group_concat(name, ';'), 7 / 2, 7 / 2.0, upper('x') || lower('Y'), strftime('%Y', '2026-02-03'), date('2026-01-31', '+1 day') FROM people", "Ana;Ben;Cleo;Dov,3,3.5,Xy,2026,2026-02-01");
                    Gives("SELECT name FROM people WHERE name LIKE '%n%' AND id IN (SELECT MAX(id) FROM people GROUP BY team) ORDER BY name COLLATE NOCASE", "Ben");
                }),
                Case("Refused", "No query writes, opens, loads, sets or reads the clock", () =>
                {
                    string folder = Directory.CreateTempSubdirectory("waffle-sql-").FullName;
                    try
                    {
                        string file = Path.Combine(folder, "out.db").Replace('\\', '/');
                        foreach (string q in new string[]
                        {
                            "ATTACH DATABASE '" + file + "' AS x", "ATTACH '" + file + "' AS x; CREATE TABLE x.t (a)", "VACUUM INTO '" + file + "'", "VACUUM", "DETACH main", "SELECT load_extension('" + file + "')", "SELECT LOAD_EXTENSION('a', 'b')",
                            "PRAGMA journal_mode", "PRAGMA writable_schema = 1", "PRAGMA temp_store_directory = '" + folder + "'", "SELECT * FROM pragma_table_info('people')", "SELECT * FROM pragma_database_list", "SELECT * FROM pragma_function_list", "PRAGMA query_only = 0",
                            "INSERT INTO people VALUES (9, 'x', 'y')", "DELETE FROM people", "DELETE FROM people RETURNING *", "UPDATE people SET name = 'x'", "UPDATE people SET name = 'x' RETURNING name", "WITH a AS (SELECT 1) DELETE FROM people", "REPLACE INTO people VALUES (1, 'x', 'y')", "INSERT INTO people SELECT * FROM people RETURNING id",
                            "CREATE TABLE t (a)", "CREATE TEMP TABLE t AS SELECT 1", "CREATE VIEW v AS SELECT 1", "CREATE TEMP TRIGGER g AFTER INSERT ON people BEGIN SELECT 1; END", "CREATE VIRTUAL TABLE f USING fts5(x)", "CREATE INDEX i ON people (name)", "DROP TABLE people", "ALTER TABLE people RENAME TO p", "REINDEX", "ANALYZE",
                            "BEGIN", "COMMIT", "SAVEPOINT s", "ROLLBACK", "EXPLAIN DELETE FROM people",
                            "SELECT random()", "SELECT randomblob(8)", "SELECT CURRENT_TIMESTAMP", "SELECT current_date", "SELECT date('now')", "SELECT DateTime( ' NOW ' )", "SELECT julianday()", "SELECT strftime('%s')", "SELECT unixepoch ( )",
                            "SELECT name FROM people WHERE id = (SELECT id FROM people WHERE name = (INSERT INTO people VALUES (7, 'q', 'r') RETURNING name))"
                        }) Fails(q);
                        CoreAssert.Equal(0, Directory.GetFileSystemEntries(folder).Length, "files made");
                    }
                    finally
                    {
                        Directory.Delete(folder, true);
                    }
                }),
                Case("OneStatement", "A second statement is refused, whatever it is", () =>
                {
                    foreach (string q in new string[] { "SELECT 1; SELECT 2", "SELECT 1; DROP TABLE people", "SELECT 1;; /* x */ PRAGMA user_version", "SELECT 1; nonsense", "SELECT 1; ATTACH 'x' AS y; SELECT 2" }) CoreAssert.Equal("more than one statement", SqlSandbox.Run(_Setup, q).Problem, q);
                    foreach (string q in new string[] { "", "  \n", "-- only a comment", ";;;", "/* open" }) CoreAssert.Equal("there is no query", SqlSandbox.Run(_Setup, q).Problem, q);
                }),
                Case("Bounded", "Endless and greedy queries stop at a limit, and at the same one each time", () =>
                {
                    string many = "people a, people b, people c, people d, people e, people f, people g, people h, people i, people j, people k, people l";
                    foreach (string q in new string[]
                    {
                        "WITH RECURSIVE n(i) AS (SELECT 1 UNION ALL SELECT i + 1 FROM n) SELECT COUNT(*) FROM n", "WITH RECURSIVE n(i) AS (SELECT 1 UNION ALL SELECT i + 1 FROM n) SELECT i FROM n",
                        "WITH RECURSIVE n(i) AS (SELECT 'x' UNION ALL SELECT i || i FROM n) SELECT COUNT(*) FROM n", "WITH RECURSIVE n(i) AS (SELECT zeroblob(1900) UNION ALL SELECT zeroblob(1900) FROM n) SELECT COUNT(*) FROM n ORDER BY 1",
                        "SELECT COUNT(*) FROM " + many, "SELECT a.name FROM " + many + " ORDER BY b.name, c.name", "SELECT zeroblob(1000000000)", "SELECT printf('%1000000d', 1)", "SELECT replace(hex(zeroblob(900)), '0', hex(zeroblob(900)))",
                        "SELECT group_concat(a.name || b.name) FROM people a, people b, people c, people d, people e", "WITH RECURSIVE n(i) AS (SELECT 1 UNION ALL SELECT i + 1 FROM n WHERE i < 2000) SELECT i FROM n",
                        "SELECT COUNT(*) FROM " + many + " WHERE instr(hex(zeroblob(900 + l.id)), hex(zeroblob(800 + k.id)) || '1') > 0", "SELECT COUNT(*) FROM " + many + " WHERE hex(zeroblob(900 + a.id + l.id + k.id + b.id)) LIKE '%0%0%0%0%0%0%0%0%0%0%0%0%0%0%0%0%0%0%0%0%0%0%0%0%1'",
                        "SELECT " + String.Join(", ", Enumerable.Repeat("1", 60)), "SELECT " + String.Concat(Enumerable.Repeat("(1 + ", 400)) + "1" + new string(')', 400), String.Join(" UNION ALL ", Enumerable.Repeat("SELECT 1", 100)), "SELECT 1 " + new string(' ', SqlSandbox.MaxQuery), "SELECT '\0'"
                    })
                    {
                        Stopwatch time = Stopwatch.StartNew();
                        string? first = SqlSandbox.Run(_Setup, q).Problem;
                        CoreAssert.True(time.Elapsed < TimeSpan.FromSeconds(60), "took " + time.Elapsed + ": " + q);
                        CoreAssert.True(first != null, "ran: " + q);
                        CoreAssert.Equal(first, SqlSandbox.Run(_Setup, q).Problem, q);
                    }
                    // Work of a usual size is far from the limit.
                    Gives("SELECT COUNT(*) FROM people a, people b, people c, people d, people e, people f, people g, people h", "65536");
                }),
                Case("Apart", "Runs do not see each other, also at the same time", () =>
                {
                    Parallel.For(0, 64, i =>
                    {
                        string n = i.ToString(CultureInfo.InvariantCulture);
                        CoreAssert.Equal(n, Text(SqlSandbox.Run("CREATE TABLE t (a INTEGER); INSERT INTO t VALUES (" + n + ");", "SELECT a FROM t")), "run " + n);
                    });
                    CoreAssert.True(SqlSandbox.Run(_Setup, "SELECT a FROM t").Problem!.Contains("no such table", StringComparison.Ordinal), "tables of another run");
                })
            });
        }

        internal static string Text(SqlOutcome outcome)
        {
            return outcome.Problem != null ? "problem: " + outcome.Problem : String.Join("/", outcome.Rows.Select(r => String.Join(",", r.Select(v => v == null ? "NULL" : Convert.ToString(v, CultureInfo.InvariantCulture)))));
        }

        private static void Gives(string query, string expected)
        {
            CoreAssert.Equal(expected, Text(SqlSandbox.Run(_Setup, query)), query);
        }

        private static void Fails(string query)
        {
            SqlOutcome o = SqlSandbox.Run(_Setup, query);
            CoreAssert.True(o.Problem != null && o.Rows.Count < 1, "ran: " + query + " gave " + Text(o));
        }

        private static TestCaseDescriptor Case(string id, string name, Action body)
        {
            return new TestCaseDescriptor(_Suite, id, name, ct =>
            {
                body();
                return Task.CompletedTask;
            });
        }
    }
}
