namespace Waffle.Generators.Code.Edits
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.Json;
    using Waffle.Cases;
    using Waffle.Exceptions;
    using Waffle.Graders;
    using Waffle.Serialization;

    /// <summary>
    /// editBlocks: the response holds edits of files, as find and replace blocks or as a unified diff, which are applied
    /// in order. Args: files and expected (JSON objects of path to text), format (blocks or diff), and for blocks the
    /// markers open, middle and close. Results: &lt;id&gt;.format (the edits can be read), &lt;id&gt;.applies (the lines
    /// to find of every edit are in the file exactly once), &lt;id&gt;.result (every file equals its expected text), and
    /// for a diff &lt;id&gt;.lines (the line numbers are right, informational). A hunk whose lines are in the file more
    /// than once applies when its line number names one of the places. White space at the end of lines and blank lines at
    /// the end of a file do not count. Thread safe (stateless).
    /// </summary>
    public class EditBlocksChecker : ICaseChecker
    {
        /// <summary>
        /// Checker name.
        /// </summary>
        public const string CheckerName = "editBlocks";

        /// <summary>
        /// Longest response that is read, in characters.
        /// </summary>
        public const int MaxResponse = 200000;

        /// <inheritdoc />
        public string Name
        {
            get { return CheckerName; }
        }

        /// <inheritdoc />
        public List<CheckResult> Check(CheckerContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            Dictionary<string, List<string>> files = Files(context.Check, "files");
            Dictionary<string, List<string>> expected = Files(context.Check, "expected");
            string format = Arg(context.Check, "format");
            if (format != "blocks" && format != "diff") throw new GraderException("editBlocks check '" + context.Check.Id + "' has the unknown format '" + format + "'.");
            EditBlockFormat? blocks = format == "blocks" ? Markers(context.Check) : null;

            FileEditReply reply;
            if (context.Response.Length > MaxResponse) reply = new FileEditReply { Problem = "the response is longer than " + MaxResponse + " characters" };
            else
            {
                List<string> lines = ResponseText.Lines(context.Response);
                reply = blocks != null ? blocks.Read(lines) : UnifiedDiff.Read(lines);
            }
            string id = context.Check.Id;
            List<CheckResult> ret = new List<CheckResult> { CheckResults.Make(context.Check, id + ".format", reply.Problem == null, "checker", reply.Problem ?? reply.Edits.Count + " edits read") };
            if (reply.Problem != null)
            {
                ret.Add(CheckResults.Make(context.Check, id + ".applies", false, "checker", "not tried: " + reply.Problem));
                ret.Add(CheckResults.Make(context.Check, id + ".result", false, "checker", "not tried: " + reply.Problem));
                return ret;
            }

            List<string> problems = new List<string>();
            List<string> shifted = new List<string>();
            Dictionary<string, int> moved = new Dictionary<string, int>(StringComparer.Ordinal);
            for (int i = 0; i < reply.Edits.Count; i++)
            {
                FileEdit e = reply.Edits[i];
                string label = "edit " + (i + 1) + " (" + e.Path + ")";
                List<string>? file;
                if (!files.TryGetValue(e.Path, out file))
                {
                    problems.Add(label + ": no such file");
                    continue;
                }
                // The line numbers of a diff count in the file before any hunk of the diff.
                int delta;
                moved.TryGetValue(e.Path, out delta);
                int? stated = e.Line == null ? null : e.Line.Value - 1 + delta;
                List<int> places = Places(file, e.Find);
                bool named = stated != null && places.Contains(stated.Value);
                if (places.Count < 1 || (places.Count > 1 && !named))
                {
                    problems.Add(label + ": the lines to find are in the file " + places.Count + " times");
                    continue;
                }
                int at = named ? stated!.Value : places[0];
                if (!named) shifted.Add(label);
                file.RemoveRange(at, e.Find.Count);
                file.InsertRange(at, e.Replace);
                moved[e.Path] = delta + e.Replace.Count - e.Find.Count;
            }
            ret.Add(CheckResults.Make(context.Check, id + ".applies", problems.Count < 1, "checker", problems.Count < 1 ? "every edit fits exactly one place" : String.Join("; ", problems)));
            string? difference = Difference(files, expected);
            ret.Add(CheckResults.Make(context.Check, id + ".result", difference == null, "checker", difference ?? "every file is as expected"));
            if (blocks == null)
            {
                CheckResult numbers = CheckResults.Make(context.Check, id + ".lines", shifted.Count < 1 && problems.Count < 1, "checker", shifted.Count < 1 && problems.Count < 1 ? "the line numbers are right" : "wrong or missing line numbers: " + String.Join("; ", shifted.Concat(problems)));
                numbers.Required = false;
                ret.Add(numbers);
            }
            return ret;
        }

        /// <summary>
        /// The places at which lines are in a file, without regard to white space at their ends.
        /// </summary>
        /// <param name="file">Lines of the file. Not null.</param>
        /// <param name="find">Lines to find. Not null.</param>
        /// <returns>Zero-based indexes of the first line.</returns>
        public static List<int> Places(IReadOnlyList<string> file, IReadOnlyList<string> find)
        {
            Guard.NoNulls(file, nameof(file));
            Guard.NoNulls(find, nameof(find));
            List<int> ret = new List<int>();
            for (int at = 0; at + find.Count <= file.Count; at++)
            {
                int k = 0;
                while (k < find.Count && file[at + k].TrimEnd() == find[k].TrimEnd()) k++;
                if (k == find.Count) ret.Add(at);
            }
            return ret;
        }

        private static string? Difference(Dictionary<string, List<string>> files, Dictionary<string, List<string>> expected)
        {
            foreach (KeyValuePair<string, List<string>> want in expected.OrderBy(f => f.Key, StringComparer.Ordinal))
            {
                List<string>? got;
                if (!files.TryGetValue(want.Key, out got)) return want.Key + " is missing";
                List<string> a = Trimmed(got);
                List<string> b = Trimmed(want.Value);
                for (int i = 0; i < Math.Max(a.Count, b.Count); i++)
                {
                    string x = i < a.Count ? a[i] : "(end)";
                    string y = i < b.Count ? b[i] : "(end)";
                    if (x != y) return want.Key + " line " + (i + 1) + " is '" + x.Trim() + "', expected '" + y.Trim() + "'" + (x.Trim() == y.Trim() ? " with other indentation" : "");
                }
            }
            return null;
        }

        private static List<string> Trimmed(List<string> lines)
        {
            List<string> ret = lines.Select(l => l.TrimEnd()).ToList();
            while (ret.Count > 0 && ret[^1].Length < 1) ret.RemoveAt(ret.Count - 1);
            return ret;
        }

        private static EditBlockFormat Markers(CheckSpec check)
        {
            try
            {
                return new EditBlockFormat(Arg(check, "open"), Arg(check, "middle"), Arg(check, "close"));
            }
            catch (ArgumentException e)
            {
                throw new GraderException("editBlocks check '" + check.Id + "' has unusable markers: " + e.Message, e);
            }
        }

        private static Dictionary<string, List<string>> Files(CheckSpec check, string name)
        {
            Dictionary<string, string>? files;
            try
            {
                files = JsonSerializer.Deserialize(Arg(check, name), WaffleJsonContext.Default.DictionaryStringString);
            }
            catch (JsonException e)
            {
                throw new GraderException("editBlocks check '" + check.Id + "' needs a JSON object of files in Args[\"" + name + "\"].", e);
            }
            if (files == null || files.Count < 1 || files.Values.Any(v => v == null)) throw new GraderException("editBlocks check '" + check.Id + "' has no files in Args[\"" + name + "\"].");
            return files.ToDictionary(f => f.Key, f => ResponseText.Lines(f.Value), StringComparer.Ordinal);
        }

        private static string Arg(CheckSpec check, string name)
        {
            string? value = null;
            if (check.Args == null || !check.Args.TryGetValue(name, out value) || String.IsNullOrEmpty(value)) throw new GraderException("editBlocks check '" + check.Id + "' needs Args[\"" + name + "\"].");
            return value;
        }
    }
}
