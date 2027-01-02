namespace Waffle.Graders.Checkers
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.Json;
    using Waffle.Exceptions;

    /// <summary>
    /// csvRoundTrip: the response (a single surrounding code fence is removed) must parse as RFC 4180 CSV and the
    /// rows must equal Args["expected"], a JSON array of arrays of strings (header row included), cell for cell.
    /// Args["delimiter"] is another separator than the comma. With Args["quotes"] minimal there is a second result,
    /// &lt;id&gt;.quotes: only cells that need quotes have them, apart from empty text, which is "", while null in the
    /// expected rows is a cell with nothing in it. Thread safe (stateless).
    /// </summary>
    public class CsvRoundTripChecker : ICaseChecker
    {
        /// <inheritdoc />
        public string Name
        {
            get { return "csvRoundTrip"; }
        }

        /// <inheritdoc />
        public List<CheckResult> Check(CheckerContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            string? expectedJson;
            if (context.Check.Args == null || !context.Check.Args.TryGetValue("expected", out expectedJson) || expectedJson == null)
                throw new GraderException("csvRoundTrip check '" + context.Check.Id + "' needs Args[\"expected\"].");
            List<List<string>> expected = new List<List<string>>();
            List<List<bool>> absent = new List<List<bool>>();
            try
            {
                using (JsonDocument doc = JsonText.Parse(expectedJson))
                {
                    foreach (JsonElement r in doc.RootElement.EnumerateArray())
                    {
                        expected.Add(r.EnumerateArray().Select(c => c.GetString() ?? "").ToList());
                        absent.Add(r.EnumerateArray().Select(c => c.ValueKind == JsonValueKind.Null).ToList());
                    }
                }
            }
            catch (Exception ex) when (ex is JsonException || ex is InvalidOperationException)
            {
                throw new GraderException("csvRoundTrip check '" + context.Check.Id + "' has invalid Args[\"expected\"]: " + ex.Message, ex);
            }
            string? delimiter;
            if (!context.Check.Args.TryGetValue("delimiter", out delimiter)) delimiter = ",";
            if (delimiter == null || delimiter.Length != 1 || delimiter == "\"" || delimiter == "\n") throw new GraderException("csvRoundTrip check '" + context.Check.Id + "' needs one character as Args[\"delimiter\"].");
            string? quotes;
            bool minimal = context.Check.Args.TryGetValue("quotes", out quotes);
            if (minimal && quotes != "minimal") throw new GraderException("csvRoundTrip check '" + context.Check.Id + "' knows only minimal as Args[\"quotes\"].");
            string text = DiffGrader.NormalizeDocument(context.Response);
            string? error;
            List<List<bool>> quoted = new List<List<bool>>();
            List<List<string>> rows = CsvParser.Parse(text, delimiter[0], quoted, out error);
            string? problem = error != null ? "CSV does not parse: " + error : Difference(rows, expected);
            List<CheckResult> ret = new List<CheckResult> { CheckResults.Make(context.Check, problem == null, "checker", problem ?? rows.Count + " rows round-trip") };
            if (minimal)
            {
                string? quote = error != null ? "CSV does not parse" : Quotes(rows, quoted, expected, absent, delimiter[0]);
                ret.Add(CheckResults.Make(context.Check, context.Check.Id + ".quotes", quote == null, "checker", quote ?? "quotes only where they are needed"));
            }
            return ret;
        }

        private static string? Difference(List<List<string>> rows, List<List<string>> expected)
        {
            if (rows.Count != expected.Count) return rows.Count + " rows, expected " + expected.Count;
            for (int i = 0; i < rows.Count; i++)
            {
                if (rows[i].Count != expected[i].Count) return "row " + (i + 1) + " has " + rows[i].Count + " fields, expected " + expected[i].Count;
                for (int j = 0; j < rows[i].Count; j++)
                    if (!String.Equals(rows[i][j], expected[i][j], StringComparison.Ordinal))
                        return "row " + (i + 1) + " field " + (j + 1) + " is " + ResponseText.Quote(rows[i][j]) + ", expected " + ResponseText.Quote(expected[i][j]);
            }
            return null;
        }

        private static string? Quotes(List<List<string>> rows, List<List<bool>> quoted, List<List<string>> expected, List<List<bool>> absent, char delimiter)
        {
            // Cells of a table with another size cannot be told apart.
            if (rows.Count != expected.Count || rows.Where((r, i) => r.Count != expected[i].Count).Any()) return "the table has another size";
            for (int i = 0; i < rows.Count; i++)
                for (int j = 0; j < rows[i].Count; j++)
                {
                    string cell = rows[i][j];
                    string where = "row " + (i + 1) + " field " + (j + 1);
                    if (cell.Length < 1)
                    {
                        if (quoted[i][j] == absent[i][j]) return where + (absent[i][j] ? " has quotes, but there is no value" : " is empty text, which needs quotes");
                    }
                    else if (quoted[i][j] && cell.IndexOfAny(new char[] { delimiter, '"', '\n', '\r' }) < 0) return where + " has quotes that it does not need";
                }
            return null;
        }
    }
}
