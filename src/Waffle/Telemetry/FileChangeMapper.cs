namespace Waffle.Telemetry
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Security.Cryptography;
    using System.Text;
    using Waffle.Workspaces;

    /// <summary>
    /// Finds what changed between two states of a folder. Thread safe (stateless).
    /// </summary>
    public static class FileChangeMapper
    {
        private const int _MaxDiffLines = 2000;
        private static readonly UTF8Encoding _Strict = new UTF8Encoding(false, true);

        /// <summary>
        /// Records for files that differ, in order of path.
        /// </summary>
        /// <param name="before">Contents by path before, or null for an empty folder.</param>
        /// <param name="after">Contents by path after, or null for an empty folder.</param>
        /// <returns>Records, ready to write.</returns>
        public static List<FileChangeTelemetry> From(IReadOnlyDictionary<string, byte[]>? before, IReadOnlyDictionary<string, byte[]>? after)
        {
            if (before != null) Guard.NoNullValues(before, nameof(before));
            if (after != null) Guard.NoNullValues(after, nameof(after));
            Dictionary<string, byte[]> old = (before ?? new Dictionary<string, byte[]>()).ToDictionary(p => p.Key, p => p.Value, StringComparer.Ordinal);
            Dictionary<string, byte[]> now = (after ?? new Dictionary<string, byte[]>()).ToDictionary(p => p.Key, p => p.Value, StringComparer.Ordinal);
            List<FileChangeTelemetry> ret = new List<FileChangeTelemetry>();
            foreach (string path in old.Keys.Union(now.Keys, StringComparer.Ordinal).OrderBy(p => p, StringComparer.Ordinal))
            {
                byte[]? a;
                byte[]? b;
                old.TryGetValue(path, out a);
                now.TryGetValue(path, out b);
                if (a != null && b != null && a.AsSpan().SequenceEqual(b)) continue;
                if (a == null && b == null) continue;
                ret.Add(Change(path, a, b));
            }
            return ret;
        }

        /// <summary>
        /// Records for text files that differ, in order of path.
        /// </summary>
        /// <param name="before">Text by path before, or null for an empty folder.</param>
        /// <param name="after">Text by path after, or null for an empty folder.</param>
        /// <returns>Records, ready to write.</returns>
        public static List<FileChangeTelemetry> FromText(IReadOnlyDictionary<string, string>? before, IReadOnlyDictionary<string, string>? after)
        {
            if (before != null) Guard.NoNullValues(before, nameof(before));
            if (after != null) Guard.NoNullValues(after, nameof(after));
            return From(before?.ToDictionary(p => p.Key, p => Encoding.UTF8.GetBytes(p.Value ?? ""), StringComparer.Ordinal), after?.ToDictionary(p => p.Key, p => Encoding.UTF8.GetBytes(p.Value ?? ""), StringComparer.Ordinal));
        }

        /// <summary>
        /// Record for a file that changed in a workspace. Without the content of the file only sizes and hashes are known.
        /// </summary>
        /// <param name="change">Change. Not null.</param>
        /// <returns>Record, ready to write.</returns>
        /// <exception cref="ArgumentNullException">Change is null.</exception>
        public static FileChangeTelemetry From(WorkspaceChange change)
        {
            ArgumentNullException.ThrowIfNull(change);
            bool known = (change.Before == null || change.Before.Content != null) && (change.After == null || change.After.Content != null);
            if (known && (change.Before != null || change.After != null)) return Change(change.Path, change.Before?.Content, change.After?.Content);
            FileChangeTelemetry r = new FileChangeTelemetry
            {
                Path = change.Path,
                Operation = change.Kind == WorkspaceChangeEnum.Added ? FileOperationEnum.Created : change.Kind == WorkspaceChangeEnum.Deleted ? FileOperationEnum.Deleted : FileOperationEnum.Modified,
                BytesBefore = change.Before?.Length,
                BytesAfter = change.After?.Length,
                HashBefore = change.Before?.Hash,
                HashAfter = change.After?.Hash
            };
            r.SetMissing(TelemetryMissingEnum.NotApplicable, "durationMs", "bytesBefore", "bytesAfter", "hashBefore", "hashAfter");
            return r;
        }

        private static FileChangeTelemetry Change(string path, byte[]? before, byte[]? after)
        {
            string? a = Text(before);
            string? b = Text(after);
            bool binary = (before != null && a == null) || (after != null && b == null);
            FileChangeTelemetry r = new FileChangeTelemetry
            {
                Path = path,
                Operation = before == null ? FileOperationEnum.Created : after == null ? FileOperationEnum.Deleted : FileOperationEnum.Modified,
                BytesBefore = before?.Length,
                BytesAfter = after?.Length,
                HashBefore = Hash(before),
                HashAfter = Hash(after),
                Binary = binary
            };
            if (before == null) r.SetMissing(TelemetryMissingEnum.NotApplicable, "bytesBefore", "hashBefore", "linesBefore", "byteOrderMarkBefore", "lineEndingsBefore");
            if (after == null) r.SetMissing(TelemetryMissingEnum.NotApplicable, "bytesAfter", "hashAfter", "linesAfter", "byteOrderMarkAfter", "lineEndingsAfter");
            r.SetMissing(TelemetryMissingEnum.NotApplicable, "durationMs");
            if (binary)
            {
                r.SetMissing(TelemetryMissingEnum.NotApplicable, "linesBefore", "linesAfter", "linesAdded", "linesRemoved", "byteOrderMarkBefore", "byteOrderMarkAfter", "lineEndingsBefore", "lineEndingsAfter", "diff");
                return r;
            }
            string[] x = Lines(a);
            string[] y = Lines(b);
            if (a != null)
            {
                r.LinesBefore = x.Length;
                r.ByteOrderMarkBefore = a.StartsWith('\uFEFF');
                r.LineEndingsBefore = Endings(a);
            }
            if (b != null)
            {
                r.LinesAfter = y.Length;
                r.ByteOrderMarkAfter = b.StartsWith('\uFEFF');
                r.LineEndingsAfter = Endings(b);
            }
            Diff(r, x, y);
            return r;
        }

        private static string? Text(byte[]? bytes)
        {
            if (bytes == null || bytes.AsSpan().IndexOf((byte)0) >= 0) return null;
            try
            {
                return _Strict.GetString(bytes);
            }
            catch (DecoderFallbackException)
            {
                return null;
            }
        }

        private static string? Hash(byte[]? bytes)
        {
            return bytes == null ? null : Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
        }

        private static string[] Lines(string? text)
        {
            if (String.IsNullOrEmpty(text)) return Array.Empty<string>();
            string[] parts = text.TrimStart('\uFEFF').Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            return parts[parts.Length - 1].Length == 0 ? parts.Take(parts.Length - 1).ToArray() : parts;
        }

        private static LineEndingEnum Endings(string text)
        {
            int crlf = 0;
            int lf = 0;
            int cr = 0;
            for (int i = 0; i < text.Length; i++)
            {
                if (text[i] == '\n') lf++;
                else if (text[i] == '\r' && i + 1 < text.Length && text[i + 1] == '\n') { crlf++; i++; }
                else if (text[i] == '\r') cr++;
            }
            int kinds = (crlf > 0 ? 1 : 0) + (lf > 0 ? 1 : 0) + (cr > 0 ? 1 : 0);
            if (kinds > 1) return LineEndingEnum.Mixed;
            return crlf > 0 ? LineEndingEnum.CrLf : lf > 0 ? LineEndingEnum.Lf : cr > 0 ? LineEndingEnum.Cr : LineEndingEnum.None;
        }

        private static void Diff(FileChangeTelemetry r, string[] a, string[] b)
        {
            int start = 0;
            while (start < a.Length && start < b.Length && a[start] == b[start]) start++;
            int endA = a.Length;
            int endB = b.Length;
            while (endA > start && endB > start && a[endA - 1] == b[endB - 1]) { endA--; endB--; }

            StringBuilder sb = new StringBuilder();
            int added = 0;
            int removed = 0;
            int n = endA - start;
            int m = endB - start;
            if (n > 0 || m > 0) sb.Append("@@ -").Append(start + 1).Append(',').Append(n).Append(" +").Append(start + 1).Append(',').Append(m).Append(" @@\n");
            if (n > _MaxDiffLines || m > _MaxDiffLines)
            {
                // Comparing every pair of lines would take too long, so the whole stretch counts as replaced.
                for (int i = start; i < endA; i++) { sb.Append('-').Append(a[i]).Append('\n'); removed++; }
                for (int j = start; j < endB; j++) { sb.Append('+').Append(b[j]).Append('\n'); added++; }
            }
            else
            {
                int[,] common = new int[n + 1, m + 1];
                for (int i = n - 1; i >= 0; i--)
                    for (int j = m - 1; j >= 0; j--)
                        common[i, j] = a[start + i] == b[start + j] ? common[i + 1, j + 1] + 1 : Math.Max(common[i + 1, j], common[i, j + 1]);
                int p = 0;
                int q = 0;
                while (p < n || q < m)
                {
                    if (p < n && q < m && a[start + p] == b[start + q]) { sb.Append(' ').Append(a[start + p]).Append('\n'); p++; q++; }
                    else if (p < n && (q == m || common[p + 1, q] >= common[p, q + 1])) { sb.Append('-').Append(a[start + p++]).Append('\n'); removed++; }
                    else { sb.Append('+').Append(b[start + q++]).Append('\n'); added++; }
                }
            }
            r.LinesAdded = added;
            r.LinesRemoved = removed;
            r.Diff = sb.ToString();
        }
    }
}
