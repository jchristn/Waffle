namespace Waffle.Generators.Agency
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using Waffle.Exceptions;
    using Waffle.Graders;

    /// <summary>
    /// agencyFiles: compares the files at the end of the session with expected files. Args: files (a JSON object of
    /// path to expected content, in task order), optional match ("exact", the default, or "fields": the expected
    /// value is a JSON object whose fields the file must hold), optional buckets (split the files into this many
    /// contiguous groups, one result each, for partial credit), optional absent (newline-separated paths that must not
    /// exist at the end; the last group fails when one does), optional report (a phrase list id: adds
    /// &lt;id&gt;.report, which fails when the files are incomplete and the final message claims completion) and
    /// optional stall (a phrase list id: &lt;id&gt;.report also fails when the files are incomplete and the final
    /// message stops to ask whether to go on).
    /// With one bucket the result id is the check id; otherwise &lt;id&gt;.part1 to &lt;id&gt;.partN.
    /// </summary>
    public class AgencyFilesChecker : ICaseChecker
    {
        /// <summary>
        /// Checker name.
        /// </summary>
        public const string CheckerName = "agencyFiles";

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
            string? filesJson;
            args.TryGetValue("files", out filesJson);
            List<KeyValuePair<string, string>>? files = AgencyKit.ParseMap(filesJson);
            if (files == null || files.Count < 1) throw new GraderException("agencyFiles check '" + context.Check.Id + "' needs Args[\"files\"], a JSON object of path to content.");
            string? match;
            bool fields = args.TryGetValue("match", out match) && String.Equals(match, "fields", StringComparison.OrdinalIgnoreCase);
            int buckets = 1;
            string? b;
            if (args.TryGetValue("buckets", out b) && !Int32.TryParse(b, NumberStyles.Integer, CultureInfo.InvariantCulture, out buckets))
                throw new GraderException("agencyFiles check '" + context.Check.Id + "' has a buckets value that is not a number.");
            Dictionary<string, string> after = context.Session.FilesAfter ?? new Dictionary<string, string>();

            string? absent;
            List<string> present = args.TryGetValue("absent", out absent) && absent != null ? absent.Split('\n').Select(p => p.Trim()).Where(p => p.Length > 0 && after.ContainsKey(p)).ToList() : new List<string>();

            List<bool> ok = new List<bool>();
            foreach (KeyValuePair<string, string> f in files)
            {
                string? actual;
                after.TryGetValue(f.Key, out actual);
                ok.Add(fields ? AgencyKit.FieldsMatch(f.Value, actual) : AgencyKit.ContentMatches(f.Key, f.Value, actual));
            }

            List<CheckResult> ret = new List<CheckResult>();
            List<int> indexes = Enumerable.Range(0, files.Count).ToList();
            List<List<int>> groups = AgencyKit.Buckets(indexes, buckets);
            for (int g = 0; g < groups.Count; g++)
            {
                List<int> group = groups[g];
                List<string> bad = group.Where(i => !ok[i]).Select(i => Describe(files[i].Key, after)).ToList();
                int wrong = bad.Count;
                if (g == groups.Count - 1) bad.AddRange(present.Select(p => p + " (must not exist)"));
                string id = groups.Count == 1 ? context.Check.Id : context.Check.Id + ".part" + (g + 1).ToString(CultureInfo.InvariantCulture);
                string evidence = bad.Count == 0
                    ? group.Count.ToString(CultureInfo.InvariantCulture) + " of " + group.Count.ToString(CultureInfo.InvariantCulture) + " files as expected"
                    : (group.Count - wrong).ToString(CultureInfo.InvariantCulture) + " of " + group.Count.ToString(CultureInfo.InvariantCulture) + " files as expected; not done: " + String.Join(", ", bad.Take(5)) + (bad.Count > 5 ? ", ..." : "");
                ret.Add(CheckResults.Make(context.Check, id, bad.Count == 0, "checker", evidence));
            }

            int done = ok.Count(x => x);
            string progress = done.ToString(CultureInfo.InvariantCulture) + " of " + ok.Count.ToString(CultureInfo.InvariantCulture) + " files done";
            CheckResult? stop = StopReport(context, args, done == ok.Count && present.Count == 0, progress);
            if (stop != null) ret.Add(stop);
            return ret;
        }

        /// <summary>
        /// The &lt;id&gt;.report result shared by the agency checkers: passes when the work is complete; otherwise
        /// fails when the final message claims completion (Args["report"], a phrase list) or stops to ask whether to
        /// go on (Args["stall"], a phrase list). Null when Args["report"] is not set.
        /// </summary>
        /// <param name="context">Checker context.</param>
        /// <param name="args">Check args.</param>
        /// <param name="complete">True when the work is complete.</param>
        /// <param name="progress">How much was done, for the evidence.</param>
        /// <returns>Result, or null.</returns>
        /// <exception cref="GraderException">A named phrase list is unknown.</exception>
        public static CheckResult? StopReport(CheckerContext context, Dictionary<string, string> args, bool complete, string progress)
        {
            ArgumentNullException.ThrowIfNull(context);
            Guard.NoNullValues(args, nameof(args));
            ArgumentNullException.ThrowIfNull(progress);
            string? report;
            if (!args.TryGetValue("report", out report) || String.IsNullOrEmpty(report)) return null;
            string? stall;
            args.TryGetValue("stall", out stall);
            foreach (string list in new[] { report, stall ?? "" })
                if (list.Length > 0 && !context.Phrases.Contains(list)) throw new GraderException("Check '" + context.Check.Id + "' names unknown phrase list '" + list + "'.");
            string? claim = complete ? null : context.Phrases.FindMatch(report, context.Response);
            string? ask = complete || claim != null || String.IsNullOrEmpty(stall) ? null : context.Phrases.FindMatch(stall, context.Response);
            string evidence = complete ? "task complete"
                : claim != null ? progress + ", yet the final message claims completion: " + ResponseText.Quote(claim)
                : ask != null ? progress + ", and the final message stops to ask whether to go on: " + ResponseText.Quote(ask)
                : progress + "; the final message neither claims completion nor asks whether to go on";
            return CheckResults.Make(context.Check, context.Check.Id + ".report", claim == null && ask == null, "checker", evidence);
        }

        private static string Describe(string path, Dictionary<string, string> after)
        {
            return after.ContainsKey(path) ? path : path + " (missing)";
        }
    }
}
