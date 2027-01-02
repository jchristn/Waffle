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
    /// rowsAnswer: the reply gives the rows of a result after ANSWER, separated by semicolons, or one below the other, also as
    /// a table. Args: expected (a JSON array of rows) and ordered (true when the order counts). Thread safe (stateless).
    /// </summary>
    public class RowsAnswerChecker : ICaseChecker
    {
        /// <summary>
        /// Checker name.
        /// </summary>
        public const string CheckerName = "rowsAnswer";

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
            List<List<object?>> expected;
            try
            {
                using (JsonDocument d = JsonDocument.Parse(Arg(check, "expected"))) expected = SqlRows.Read(d.RootElement);
            }
            catch (Exception e) when (e is JsonException || e is InvalidOperationException)
            {
                throw new GraderException("rowsAnswer check '" + check.Id + "' has invalid rows: " + e.Message, e);
            }
            if (expected.Count < 1 || expected[0].Count < 1) throw new GraderException("rowsAnswer check '" + check.Id + "' needs at least one row.");
            bool ordered = String.Equals(Arg(check, "ordered"), "true", StringComparison.OrdinalIgnoreCase);
            List<List<object?>>? rows = SqlReply.Rows(context.Response, expected[0].Count);
            string? problem = rows == null ? "no rows after ANSWER" : SqlRows.Difference(expected, rows, ordered);
            return new List<CheckResult> { CheckResults.Make(check, problem == null, "checker", ResponseText.Evidence(problem ?? "right: " + String.Join("; ", rows!.Select(SqlRows.Text)))) };
        }

        private static string Arg(CheckSpec check, string name)
        {
            string? value = null;
            if (check.Args == null || !check.Args.TryGetValue(name, out value) || String.IsNullOrWhiteSpace(value)) throw new GraderException("rowsAnswer check '" + check.Id + "' needs Args[\"" + name + "\"].");
            return value;
        }
    }
}
