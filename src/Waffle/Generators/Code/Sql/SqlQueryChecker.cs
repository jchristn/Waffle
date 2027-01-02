namespace Waffle.Generators.Code.Sql
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.Json;
    using Waffle.Cases;
    using Waffle.Exceptions;
    using Waffle.Graders;

    /// <summary>
    /// sqlQuery: the reply holds one SQLite query, which runs in databases in memory that the model did not see. It can only
    /// read, and its steps, rows and texts are limited. Args: databases (a JSON array of the statements that make each
    /// database), expected (a JSON array with the rows for each database) and ordered (true when the order of the rows
    /// counts). Results: &lt;id&gt; passes when every database gives the expected rows, with columns compared by position,
    /// and an informational &lt;id&gt;.runs says whether the query was found and ran. Thread safe (stateless).
    /// </summary>
    public class SqlQueryChecker : ICaseChecker
    {
        /// <summary>
        /// Checker name.
        /// </summary>
        public const string CheckerName = "sqlQuery";

        /// <inheritdoc />
        public string Name
        {
            get { return CheckerName; }
        }

        /// <inheritdoc />
        public List<CheckResult> Check(CheckerContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            CheckSpec check = context.Check;
            List<string> databases;
            List<List<List<object?>>> expected;
            try
            {
                using (JsonDocument d = JsonDocument.Parse(Arg(check, "databases"))) databases = d.RootElement.EnumerateArray().Select(e => e.GetString() ?? "").ToList();
                using (JsonDocument d = JsonDocument.Parse(Arg(check, "expected"))) expected = d.RootElement.EnumerateArray().Select(SqlRows.Read).ToList();
            }
            catch (Exception e) when (e is JsonException || e is InvalidOperationException)
            {
                throw new GraderException("sqlQuery check '" + check.Id + "' has invalid databases or rows: " + e.Message, e);
            }
            if (databases.Count < 1 || databases.Count != expected.Count) throw new GraderException("sqlQuery check '" + check.Id + "' needs the expected rows of each database.");
            bool ordered = String.Equals(Arg(check, "ordered"), "true", StringComparison.OrdinalIgnoreCase);

            string? query = SqlReply.Query(context.Response);
            if (query == null) return Results(check, false, "no query in a block of code", false, "not run: no query");
            for (int i = 0; i < databases.Count; i++)
            {
                SqlOutcome outcome = SqlSandbox.Run(databases[i], query);
                if (outcome.Problem != null) return Results(check, false, outcome.Problem, false, "not run: " + outcome.Problem);
                string? difference = SqlRows.Difference(expected[i], outcome.Rows, ordered);
                if (difference != null) return Results(check, true, "ran", false, "database " + (i + 1) + " of " + databases.Count + ": " + difference);
            }
            return Results(check, true, "ran", true, "right in all " + databases.Count + " databases");
        }

        private static List<CheckResult> Results(CheckSpec check, bool ran, string why, bool passed, string evidence)
        {
            CheckResult runs = CheckResults.Make(check, check.Id + ".runs", ran, "checker", ResponseText.Evidence(why));
            runs.Required = false;
            return new List<CheckResult> { CheckResults.Make(check, passed, "checker", ResponseText.Evidence(evidence)), runs };
        }

        private static string Arg(CheckSpec check, string name)
        {
            string? value = null;
            if (check.Args == null || !check.Args.TryGetValue(name, out value) || String.IsNullOrWhiteSpace(value)) throw new GraderException("sqlQuery check '" + check.Id + "' needs Args[\"" + name + "\"].");
            return value;
        }
    }
}
