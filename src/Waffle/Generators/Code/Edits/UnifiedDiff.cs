namespace Waffle.Generators.Code.Edits
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text;
    using System.Text.RegularExpressions;

    /// <summary>
    /// Reads and writes unified diffs. Thread safe (stateless).
    /// </summary>
    public static class UnifiedDiff
    {
        /// <summary>
        /// Most lines of a file that Write compares.
        /// </summary>
        public const int MaxLines = 2000;

        private static readonly Regex _Hunk = new Regex(@"^@@(?: -(?<l>\d{1,9})(?:,\d{1,9})? \+\d{1,9}(?:,\d{1,9})?)?(?: @@.*| ?\.\.\..*)?\s*$", RegexOptions.CultureInvariant, TimeSpan.FromSeconds(2));

        /// <summary>
        /// Read the hunks of a reply. Text outside the diff is ignored. Line numbers may be missing or wrong. A line
        /// inside a code fence must belong to the diff.
        /// </summary>
        /// <param name="lines">Lines of the reply. Not null.</param>
        /// <returns>One edit per hunk, or the problem.</returns>
        public static FileEditReply Read(IReadOnlyList<string> lines)
        {
            Guard.NoNulls(lines, nameof(lines));
            FileEditReply ret = new FileEditReply();
            string? path = null;
            FileEdit? hunk = null;
            bool fenced = false;
            for (int i = 0; i < lines.Count; i++)
            {
                string l = lines[i];
                string at = "line " + (i + 1) + ": ";
                if (l.TrimStart().StartsWith("```", StringComparison.Ordinal) || l.TrimStart().StartsWith("~~~", StringComparison.Ordinal))
                {
                    fenced = !fenced;
                    hunk = null;
                    continue;
                }
                // A removed line can start with "-- ", so a header counts only as a pair.
                if (l.StartsWith("--- ", StringComparison.Ordinal) && i + 1 < lines.Count && lines[i + 1].StartsWith("+++ ", StringComparison.Ordinal))
                {
                    path = CleanPath(lines[i + 1].Substring(4));
                    hunk = null;
                    i++;
                    continue;
                }
                if (l.StartsWith("diff --git ", StringComparison.Ordinal) || l.StartsWith("index ", StringComparison.Ordinal))
                {
                    hunk = null;
                    continue;
                }
                if (l.StartsWith("@@", StringComparison.Ordinal))
                {
                    Match m = _Hunk.Match(l);
                    if (!m.Success) return Fail(ret, at + "not a hunk header");
                    if (path == null) return Fail(ret, at + "a hunk before the --- and +++ lines");
                    if (ret.Edits.Count >= EditBlockFormat.MaxEdits) return Fail(ret, "more than " + EditBlockFormat.MaxEdits + " hunks");
                    hunk = new FileEdit { Path = path, Line = m.Groups["l"].Success ? Int32.Parse(m.Groups["l"].Value, CultureInfo.InvariantCulture) : null };
                    ret.Edits.Add(hunk);
                    continue;
                }
                if (hunk == null)
                {
                    if (fenced && path != null && l.Trim().Length > 0) return Fail(ret, at + "outside of a hunk");
                    continue;
                }
                char kind = l.Length < 1 ? ' ' : l[0];
                string text = l.Length < 1 ? "" : l.Substring(1);
                if (kind == ' ' || kind == '-') hunk.Find.Add(text);
                if (kind == ' ' || kind == '+') hunk.Replace.Add(text);
                if (kind == ' ' || kind == '-' || kind == '+' || kind == '\\') continue;
                if (fenced) return Fail(ret, at + "a line of a hunk must start with a space, + or -");
                hunk = null;
            }
            if (ret.Edits.Count < 1) return Fail(ret, "no hunk found");
            foreach (FileEdit e in ret.Edits)
            {
                // Blank lines between a hunk and what follows it are not part of it.
                while (e.Find.Count > 0 && e.Replace.Count > 0 && e.Find[^1].Length < 1 && e.Replace[^1].Length < 1)
                {
                    e.Find.RemoveAt(e.Find.Count - 1);
                    e.Replace.RemoveAt(e.Replace.Count - 1);
                }
                if (e.Find.Count < 1) return Fail(ret, "a hunk has no line that is in the file");
            }
            return ret;
        }

        /// <summary>
        /// Write the diff of one file.
        /// </summary>
        /// <param name="path">Path. Not null.</param>
        /// <param name="before">Lines before, at most 2000. Not null.</param>
        /// <param name="after">Lines after, at most 2000. Not null.</param>
        /// <param name="context">Lines of context around a change, 0 to 2000. Usual is 3.</param>
        /// <returns>Diff text, or an empty text when nothing changed.</returns>
        /// <exception cref="ArgumentException">A file has too many lines.</exception>
        /// <exception cref="ArgumentOutOfRangeException">The context is outside the range.</exception>
        public static string Write(string path, IReadOnlyList<string> before, IReadOnlyList<string> after, int context)
        {
            ArgumentNullException.ThrowIfNull(path);
            Guard.NoNulls(before, nameof(before));
            Guard.NoNulls(after, nameof(after));
            if (before.Count > MaxLines || after.Count > MaxLines) throw new ArgumentException("A file may have at most " + MaxLines + " lines.", nameof(before));
            if (context < 0 || context > MaxLines) throw new ArgumentOutOfRangeException(nameof(context), context, "The context has 0 to " + MaxLines + " lines.");
            List<string> script = Script(before, after);
            List<int> changes = Enumerable.Range(0, script.Count).Where(i => script[i][0] != ' ').ToList();
            StringBuilder sb = new StringBuilder();
            if (changes.Count < 1) return "";
            sb.Append("--- a/").Append(path).Append("\n+++ b/").Append(path).Append('\n');
            int at = 0;
            while (at < changes.Count)
            {
                int last = at;
                while (last + 1 < changes.Count && changes[last + 1] - changes[last] <= 2 * context) last++;
                int from = Math.Max(0, changes[at] - context);
                int to = Math.Min(script.Count - 1, changes[last] + context);
                List<string> part = script.GetRange(from, to - from + 1);
                int oldLine = script.Take(from).Count(l => l[0] != '+') + 1;
                int newLine = script.Take(from).Count(l => l[0] != '-') + 1;
                sb.Append("@@ -").Append(oldLine).Append(',').Append(part.Count(l => l[0] != '+')).Append(" +").Append(newLine).Append(',').Append(part.Count(l => l[0] != '-')).Append(" @@\n");
                foreach (string l in part) sb.Append(l).Append('\n');
                at = last + 1;
            }
            return sb.ToString();
        }

        private static List<string> Script(IReadOnlyList<string> a, IReadOnlyList<string> b)
        {
            // Length of the longest common subsequence of the rest of both files.
            int[,] common = new int[a.Count + 1, b.Count + 1];
            for (int i = a.Count - 1; i >= 0; i--)
                for (int k = b.Count - 1; k >= 0; k--)
                    common[i, k] = a[i] == b[k] ? common[i + 1, k + 1] + 1 : Math.Max(common[i + 1, k], common[i, k + 1]);
            List<string> ret = new List<string>();
            int x = 0;
            int y = 0;
            while (x < a.Count || y < b.Count)
            {
                if (x < a.Count && y < b.Count && a[x] == b[y])
                {
                    ret.Add(" " + a[x++]);
                    y++;
                }
                else if (x < a.Count && (y >= b.Count || common[x + 1, y] >= common[x, y + 1])) ret.Add("-" + a[x++]);
                else ret.Add("+" + b[y++]);
            }
            return ret;
        }

        private static string CleanPath(string text)
        {
            // A tab starts the time of a file in the output of diff.
            string path = text.Split('\t')[0].Trim().Trim('"', '`');
            return path.StartsWith("a/", StringComparison.Ordinal) || path.StartsWith("b/", StringComparison.Ordinal) ? path.Substring(2) : path;
        }

        private static FileEditReply Fail(FileEditReply reply, string problem)
        {
            reply.Problem = problem;
            return reply;
        }
    }
}
