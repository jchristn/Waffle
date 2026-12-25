namespace Test.Shared.Review
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text.RegularExpressions;

    /// <summary>
    /// Reads a unified diff the way a patch tool does, without using anything of the generator: headers, counts and every
    /// context and removed line must fit the file before the change.
    /// </summary>
    public static class DiffReader
    {
        private static readonly Regex _Header = new Regex(@"^@@ -(\d+),(\d+) \+(\d+),(\d+) @@$", RegexOptions.CultureInvariant);

        /// <summary>
        /// Split a diff by file.
        /// </summary>
        /// <param name="diff">Diff.</param>
        /// <returns>Lines of the hunks by path.</returns>
        public static Dictionary<string, List<string>> Files(string diff)
        {
            ArgumentNullException.ThrowIfNull(diff);
            Dictionary<string, List<string>> ret = new Dictionary<string, List<string>>(StringComparer.Ordinal);
            List<string> lines = diff.Split('\n').ToList();
            if (lines[lines.Count - 1].Length == 0) lines.RemoveAt(lines.Count - 1);
            List<string>? current = null;
            for (int i = 0; i < lines.Count; i++)
            {
                if (!lines[i].StartsWith("diff --git ", StringComparison.Ordinal))
                {
                    if (current == null) throw new InvalidOperationException("The diff does not start with a file header.");
                    current.Add(lines[i]);
                    continue;
                }
                string path = lines[i + 2].Substring("+++ b/".Length);
                if (lines[i] != "diff --git a/" + path + " b/" + path || lines[i + 1] != "--- a/" + path || lines[i + 2] != "+++ b/" + path) throw new InvalidOperationException("Bad file header for " + path);
                current = new List<string>();
                ret.Add(path, current);
                i += 2;
            }
            return ret;
        }

        /// <summary>
        /// Apply the hunks of one file.
        /// </summary>
        /// <param name="before">File before the change.</param>
        /// <param name="hunks">Hunk lines.</param>
        /// <returns>File after the change.</returns>
        public static List<string> Apply(IReadOnlyList<string> before, IReadOnlyList<string> hunks)
        {
            ArgumentNullException.ThrowIfNull(before);
            ArgumentNullException.ThrowIfNull(hunks);
            List<string> after = new List<string>();
            int read = 0;
            int i = 0;
            while (i < hunks.Count)
            {
                Match h = _Header.Match(hunks[i]);
                if (!h.Success) throw new InvalidOperationException("Expected a hunk header, found '" + hunks[i] + "'.");
                int[] n = Enumerable.Range(1, 4).Select(g => Int32.Parse(h.Groups[g].Value, CultureInfo.InvariantCulture)).ToArray();
                // A side without lines names the line before the hunk.
                while (read < n[0] - (n[1] > 0 ? 1 : 0)) after.Add(before[read++]);
                if (after.Count != n[2] - (n[3] > 0 ? 1 : 0)) throw new InvalidOperationException("Hunk '" + hunks[i] + "' starts at new line " + (after.Count + 1) + ".");
                int oldLines = 0;
                int newLines = 0;
                bool changes = false;
                for (i++; i < hunks.Count && !hunks[i].StartsWith("@@", StringComparison.Ordinal); i++)
                {
                    char mark = hunks[i][0];
                    string text = hunks[i].Substring(1);
                    if (mark != '+')
                    {
                        if (before[read] != text) throw new InvalidOperationException("Line " + (read + 1) + " is '" + before[read] + "', the diff says '" + text + "'.");
                        read++;
                        oldLines++;
                    }
                    if (mark != '-')
                    {
                        after.Add(text);
                        newLines++;
                    }
                    changes |= mark != ' ';
                }
                if (oldLines != n[1] || newLines != n[3] || !changes) throw new InvalidOperationException("Hunk counts are " + oldLines + " and " + newLines + ", the header says " + n[1] + " and " + n[3] + ".");
            }
            while (read < before.Count) after.Add(before[read++]);
            return after;
        }
    }
}
