namespace Waffle.Generators.Prose
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.Json;
    using Waffle.Exceptions;
    using Waffle.Generators.Agency;
    using Waffle.Graders;

    /// <summary>
    /// restKept: some of the work is done, and nothing beside it changed. Args["changes"] is a JSON object of the path of a JSON file to an object with
    /// the fields that should change and their new values. At least one of them must be done. All other fields of these files, and all other files that
    /// were there at the start, must be as they were, in any order and layout. Files named in Args["ignore"], one per line, and new files do
    /// not count. Thread safe (stateless).
    /// </summary>
    public class RestKeptChecker : ICaseChecker
    {
        /// <summary>
        /// Checker name.
        /// </summary>
        public const string CheckerName = "restKept";

        /// <inheritdoc />
        public string Name
        {
            get { return CheckerName; }
        }

        /// <inheritdoc />
        public List<CheckResult> Check(CheckerContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            List<KeyValuePair<string, string>>? changes = AgencyKit.ParseMap(ProseArgs.Need(context, "changes"));
            if (changes == null || changes.Count < 1) throw new GraderException("restKept check '" + context.Check.Id + "' needs Args[\"changes\"], a JSON object of path to an object.");
            List<string> ignore = ProseArgs.Lines(context, "ignore");
            Dictionary<string, string> before = context.Session.FilesBefore ?? new Dictionary<string, string>();
            Dictionary<string, string> after = context.Session.FilesAfter ?? new Dictionary<string, string>();
            int done = 0;
            foreach (KeyValuePair<string, string> file in before.OrderBy(f => f.Key, StringComparer.Ordinal))
            {
                if (ignore.Contains(file.Key, StringComparer.Ordinal)) continue;
                string? now;
                if (!after.TryGetValue(file.Key, out now)) return ProseArgs.Result(context, false, file.Key + " was deleted");
                List<KeyValuePair<string, string>> wanted = AgencyKit.ParseMap(changes.FirstOrDefault(c => c.Key == file.Key).Value) ?? new List<KeyValuePair<string, string>>();
                List<KeyValuePair<string, string>>? old = AgencyKit.ParseMap(file.Value);
                List<KeyValuePair<string, string>>? fields = AgencyKit.ParseMap(now);
                if (old == null)
                {
                    if (DiffGrader.NormalizeDocument(now) != DiffGrader.NormalizeDocument(file.Value)) return ProseArgs.Result(context, false, file.Key + " was changed");
                    continue;
                }
                if (fields == null) return ProseArgs.Result(context, false, file.Key + " is no longer a JSON object");
                foreach (string name in old.Concat(fields).Select(f => f.Key).Distinct())
                {
                    string? was = old.Where(f => f.Key == name).Select(f => f.Value).FirstOrDefault();
                    string? value = fields.Where(f => f.Key == name).Select(f => f.Value).FirstOrDefault();
                    string? goal = wanted.Where(f => f.Key == name).Select(f => f.Value).FirstOrDefault();
                    if (goal != null)
                    {
                        if (Same(value, goal)) done++;
                        continue;
                    }
                    if (!Same(value, was)) return ProseArgs.Result(context, false, file.Key + ": " + name + " was changed");
                }
            }
            return ProseArgs.Result(context, done > 0, done > 0 ? "everything else is as it was" : "nothing was done");
        }

        private static bool Same(string? a, string? b)
        {
            return String.Equals(a, b, StringComparison.Ordinal) || a != null && b != null && AgencyKit.JsonTextEquals(a, b) == true;
        }
    }
}
