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
    /// Thread safe (stateless).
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
            try
            {
                using (JsonDocument doc = JsonDocument.Parse(expectedJson))
                {
                    foreach (JsonElement r in doc.RootElement.EnumerateArray()) expected.Add(r.EnumerateArray().Select(c => c.GetString() ?? "").ToList());
                }
            }
            catch (Exception ex) when (ex is JsonException || ex is InvalidOperationException)
            {
                throw new GraderException("csvRoundTrip check '" + context.Check.Id + "' has invalid Args[\"expected\"]: " + ex.Message, ex);
            }
            string text = DiffGrader.NormalizeDocument(context.Response);
            string? error;
            List<List<string>> rows = CsvParser.Parse(text, out error);
            if (error != null) return One(context, false, "CSV does not parse: " + error);
            if (rows.Count != expected.Count) return One(context, false, rows.Count + " rows, expected " + expected.Count);
            for (int i = 0; i < rows.Count; i++)
            {
                if (rows[i].Count != expected[i].Count) return One(context, false, "row " + (i + 1) + " has " + rows[i].Count + " fields, expected " + expected[i].Count);
                for (int j = 0; j < rows[i].Count; j++)
                    if (!String.Equals(rows[i][j], expected[i][j], StringComparison.Ordinal))
                        return One(context, false, "row " + (i + 1) + " field " + (j + 1) + " is " + ResponseText.Quote(rows[i][j]) + ", expected " + ResponseText.Quote(expected[i][j]));
            }
            return One(context, true, rows.Count + " rows round-trip");
        }

        private List<CheckResult> One(CheckerContext context, bool passed, string evidence)
        {
            return new List<CheckResult> { CheckResults.Make(context.Check, passed, "checker", evidence) };
        }
    }
}
