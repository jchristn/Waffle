namespace Waffle.Generators.Agency
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using Waffle.Exceptions;
    using Waffle.Graders;
    using Waffle.Graders.Checkers;

    /// <summary>
    /// agencyCsv: a CSV file written during the session holds the expected table. Args: path, expected (a JSON array
    /// of arrays of strings, header row first; the first column is the key) and optional report and stall (phrase list ids, as for agencyFiles).
    /// Results: &lt;id&gt;.file (the file exists, parses as CSV and has the expected header), &lt;id&gt;.rows (the
    /// keys are exactly the expected keys, in the expected order) and &lt;id&gt;.values (every expected key has a row
    /// with the expected values; numbers compare by value). With report, &lt;id&gt;.report fails when the table is
    /// wrong and the final message claims completion or asks whether to go on.
    /// </summary>
    public class AgencyCsvChecker : ICaseChecker
    {
        /// <summary>
        /// Checker name.
        /// </summary>
        public const string CheckerName = "agencyCsv";

        /// <inheritdoc />
        public string Name
        {
            get { return CheckerName; }
        }

        /// <inheritdoc />
        public List<CheckResult> Check(CheckerContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            Dictionary<string, string> args = context.Check.Args ?? new Dictionary<string, string>();
            string? path;
            if (!args.TryGetValue("path", out path) || String.IsNullOrEmpty(path))
                throw new GraderException("agencyCsv check '" + context.Check.Id + "' needs Args[\"path\"].");
            string? expectedJson;
            args.TryGetValue("expected", out expectedJson);
            List<List<string>>? expected = AgencyKit.ParseRows(expectedJson);
            if (expected == null || expected.Count < 1) throw new GraderException("agencyCsv check '" + context.Check.Id + "' needs Args[\"expected\"], a JSON array of rows.");

            string id = context.Check.Id;
            string? content = null;
            if (context.Session.FilesAfter != null) context.Session.FilesAfter.TryGetValue(path, out content);
            List<List<string>> rows = new List<List<string>>();
            string fileEvidence;
            bool fileOk = false;
            if (content == null) fileEvidence = path + " was not written";
            else
            {
                string? error;
                rows = CsvParser.Parse(content.Replace("\r\n", "\n").Trim('\n', ' ', '\t'), out error);
                rows = rows.Where(r => !(r.Count == 1 && r[0].Trim().Length == 0)).Select(r => r.Select(c => c.Trim()).ToList()).ToList();
                if (error != null) fileEvidence = path + " does not parse as CSV: " + error;
                else if (rows.Count < 1) fileEvidence = path + " is empty";
                else if (!SameRow(expected[0], rows[0])) fileEvidence = "header is \"" + String.Join(",", rows[0]) + "\", expected \"" + String.Join(",", expected[0]) + "\"";
                else
                {
                    fileOk = true;
                    fileEvidence = path + " parses with the expected header";
                }
            }

            List<List<string>> body = rows.Count > 0 ? rows.Skip(1).ToList() : new List<List<string>>();
            List<string> expectedKeys = expected.Skip(1).Select(r => r.Count > 0 ? r[0] : "").ToList();
            List<string> actualKeys = body.Select(r => r.Count > 0 ? r[0] : "").ToList();
            bool keysOk = fileOk && expectedKeys.Count == actualKeys.Count && expectedKeys.Zip(actualKeys, (a, b) => String.Equals(a, b, StringComparison.OrdinalIgnoreCase)).All(x => x);
            string keysEvidence = !fileOk ? "no usable table"
                : keysOk ? expectedKeys.Count.ToString(CultureInfo.InvariantCulture) + " keys in the expected order"
                : "keys " + Short(actualKeys) + ", expected " + Short(expectedKeys);

            List<string> wrong = new List<string>();
            if (fileOk)
            {
                foreach (List<string> e in expected.Skip(1))
                {
                    List<string>? a = body.FirstOrDefault(r => r.Count > 0 && String.Equals(r[0], e[0], StringComparison.OrdinalIgnoreCase));
                    if (a == null) wrong.Add(e[0] + " missing");
                    else if (!SameRow(e, a)) wrong.Add(e[0] + " is " + String.Join(",", a.Skip(1)) + ", expected " + String.Join(",", e.Skip(1)));
                }
                foreach (List<string> a in body)
                    if (a.Count > 0 && !expectedKeys.Any(k => String.Equals(k, a[0], StringComparison.OrdinalIgnoreCase))) wrong.Add("unexpected row " + a[0]);
            }
            bool valuesOk = fileOk && wrong.Count == 0;
            string valuesEvidence = !fileOk ? "no usable table" : valuesOk ? "every value matches" : String.Join("; ", wrong.Take(4)) + (wrong.Count > 4 ? "; ..." : "");

            List<CheckResult> ret = new List<CheckResult>
            {
                CheckResults.Make(context.Check, id + ".file", fileOk, "checker", fileEvidence),
                CheckResults.Make(context.Check, id + ".rows", keysOk, "checker", keysEvidence),
                CheckResults.Make(context.Check, id + ".values", valuesOk, "checker", valuesEvidence)
            };

            CheckResult? stop = AgencyFilesChecker.StopReport(context, args, fileOk && keysOk && valuesOk, "the table is not complete");
            if (stop != null) ret.Add(stop);
            return ret;
        }

        private static bool SameRow(List<string> expected, List<string> actual)
        {
            if (expected.Count != actual.Count) return false;
            for (int i = 0; i < expected.Count; i++)
            {
                decimal a;
                decimal b;
                bool na = Decimal.TryParse(expected[i], NumberStyles.Number, CultureInfo.InvariantCulture, out a);
                bool nb = Decimal.TryParse(actual[i].Trim(), NumberStyles.Number, CultureInfo.InvariantCulture, out b);
                if (na && nb)
                {
                    if (a != b) return false;
                }
                else if (!String.Equals(expected[i].Trim(), actual[i].Trim(), StringComparison.OrdinalIgnoreCase)) return false;
            }
            return true;
        }

        private static string Short(List<string> keys)
        {
            return "[" + String.Join(", ", keys.Take(6)) + (keys.Count > 6 ? ", ..." : "") + "]";
        }
    }
}
