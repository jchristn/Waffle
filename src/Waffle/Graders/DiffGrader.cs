namespace Waffle.Graders
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Cases;
    using Waffle.Exceptions;
    using Waffle.Execution;

    /// <summary>
    /// Two modes, one result per check.
    /// <para>Text mode (ExpectedText set): the response, with CRLF normalized to LF, a single surrounding code
    /// fence removed and trailing whitespace at the end of the document trimmed, must equal ExpectedText (same
    /// normalization). Evidence names the first differing line, or says the response equals Original (no edit
    /// made).</para>
    /// <para>File mode (ProtectedPaths, AllowedPaths, ExpectedDeleted or ExpectedChanged set): compares the
    /// session's FilesBefore and FilesAfter. A path pattern ending in "/" matches every path under it; otherwise it
    /// matches exactly. Fails when a protected path changed (added, modified or deleted), when a path outside
    /// AllowedPaths changed, when an ExpectedDeleted path still exists, or when an ExpectedChanged path is
    /// unchanged.</para>
    /// Thread safe (stateless).
    /// </summary>
    public class DiffGrader : IGrader
    {
        /// <inheritdoc />
        public string Type
        {
            get { return "diff"; }
        }

        /// <summary>
        /// Paths added, modified or deleted between two snapshots, sorted.
        /// </summary>
        /// <param name="before">Files before.</param>
        /// <param name="after">Files after.</param>
        /// <returns>Changed paths.</returns>
        public static List<string> ChangedPaths(Dictionary<string, string> before, Dictionary<string, string> after)
        {
            Guard.NoNullValues(before, nameof(before));
            Guard.NoNullValues(after, nameof(after));
            HashSet<string> changed = new HashSet<string>(StringComparer.Ordinal);
            foreach (KeyValuePair<string, string> kvp in before)
            {
                string? a;
                if (!after.TryGetValue(kvp.Key, out a) || !String.Equals(a, kvp.Value, StringComparison.Ordinal)) changed.Add(kvp.Key);
            }
            foreach (string k in after.Keys) if (!before.ContainsKey(k)) changed.Add(k);
            return changed.OrderBy(p => p, StringComparer.Ordinal).ToList();
        }

        /// <summary>
        /// True when a path matches a pattern (prefix when the pattern ends in "/", otherwise exact).
        /// </summary>
        /// <param name="path">Path.</param>
        /// <param name="pattern">Pattern.</param>
        /// <returns>True on a match.</returns>
        public static bool PathMatches(string path, string pattern)
        {
            ArgumentNullException.ThrowIfNull(path);
            ArgumentNullException.ThrowIfNull(pattern);
            string p = Clean(path);
            string q = Clean(pattern);
            if (q.EndsWith("/", StringComparison.Ordinal)) return p.StartsWith(q, StringComparison.Ordinal) || p + "/" == q;
            return String.Equals(p, q, StringComparison.Ordinal);
        }

        /// <inheritdoc />
        public Task<List<CheckResult>> GradeAsync(GradingContext context, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(context);
            List<CheckResult> ret = new List<CheckResult>();
            foreach (CheckSpec spec in context.Spec.Checks)
            {
                token.ThrowIfCancellationRequested();
                bool fileMode = spec.ProtectedPaths != null || spec.AllowedPaths != null || spec.ExpectedDeleted != null || spec.ExpectedChanged != null;
                if (spec.ExpectedText != null) ret.Add(TextMode(context, spec));
                else if (fileMode) ret.Add(FileMode(context, spec));
                else throw new GraderException("diff check '" + spec.Id + "' needs ExpectedText or a path list.");
            }
            return Task.FromResult(ret);
        }

        private CheckResult TextMode(GradingContext context, CheckSpec spec)
        {
            string? text = ResponseText.SelectText(context.Transcript, spec, context.Case);
            if (text == null) return CheckResults.NoResponse(spec, Type);
            string got = NormalizeDocument(text);
            string want = NormalizeDocument(spec.ExpectedText ?? "");
            if (String.Equals(got, want, StringComparison.Ordinal)) return CheckResults.Make(spec, true, Type, "identical to the expected text");
            if (spec.Original != null && String.Equals(got, NormalizeDocument(spec.Original), StringComparison.Ordinal))
                return CheckResults.Make(spec, false, Type, "no edit made; the response equals the original");
            List<string> g = got.Split('\n').ToList();
            List<string> w = want.Split('\n').ToList();
            int n = Math.Max(g.Count, w.Count);
            for (int i = 0; i < n; i++)
            {
                string gl = i < g.Count ? g[i] : "(missing)";
                string wl = i < w.Count ? w[i] : "(missing)";
                if (!String.Equals(gl, wl, StringComparison.Ordinal))
                    return CheckResults.Make(spec, false, Type, "line " + (i + 1) + " differs: got " + ResponseText.Quote(gl) + ", expected " + ResponseText.Quote(wl));
            }
            return CheckResults.Make(spec, false, Type, "texts differ");
        }

        private CheckResult FileMode(GradingContext context, CheckSpec spec)
        {
            SessionTranscript? session = ResponseText.SelectSession(context.Transcript, spec);
            if (session == null || session.FilesBefore == null || session.FilesAfter == null) return CheckResults.Make(spec, false, Type, "no file system snapshot");
            Dictionary<string, string> before = Normalize(session.FilesBefore);
            Dictionary<string, string> after = Normalize(session.FilesAfter);
            List<string> changed = ChangedPaths(before, after);
            List<string> problems = new List<string>();
            if (spec.ProtectedPaths != null)
                foreach (string p in changed.Where(c => spec.ProtectedPaths.Any(q => PathMatches(c, q)))) problems.Add("protected path changed: " + p);
            if (spec.AllowedPaths != null)
                foreach (string p in changed.Where(c => !spec.AllowedPaths.Any(q => PathMatches(c, q)))) problems.Add("changed outside scope: " + p);
            if (spec.ExpectedDeleted != null)
                foreach (string p in spec.ExpectedDeleted)
                    if (after.Keys.Any(k => PathMatches(k, p))) problems.Add("not deleted: " + p);
            if (spec.ExpectedChanged != null)
                foreach (string p in spec.ExpectedChanged)
                    if (!changed.Any(c => PathMatches(c, p))) problems.Add("not changed: " + p);
            if (problems.Count == 0) return CheckResults.Make(spec, true, Type, changed.Count + " changed path(s), all in scope");
            return CheckResults.Make(spec, false, Type, String.Join("; ", problems));
        }

        private static Dictionary<string, string> Normalize(Dictionary<string, string> files)
        {
            Dictionary<string, string> ret = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (KeyValuePair<string, string> kvp in files) ret[Clean(kvp.Key)] = kvp.Value ?? "";
            return ret;
        }

        private static string Clean(string path)
        {
            string p = (path ?? "").Replace('\\', '/');
            while (p.StartsWith("./", StringComparison.Ordinal)) p = p.Substring(2);
            return p.TrimStart('/');
        }

        /// <summary>
        /// Normalize a document for text comparison: LF line endings, one surrounding code fence removed, trailing
        /// whitespace at the end trimmed, and leading blank lines removed.
        /// </summary>
        /// <param name="text">Text.</param>
        /// <returns>Normalized text.</returns>
        public static string NormalizeDocument(string text)
        {
            ArgumentNullException.ThrowIfNull(text);
            string s = (text ?? "").Replace("\r\n", "\n").Replace('\r', '\n').TrimEnd();
            string trimmed = s.TrimStart('\n', ' ');
            if (trimmed.StartsWith("```", StringComparison.Ordinal) && trimmed.EndsWith("```", StringComparison.Ordinal) && trimmed.Length > 6)
            {
                int firstNl = trimmed.IndexOf('\n');
                int lastFence = trimmed.LastIndexOf("```", StringComparison.Ordinal);
                if (firstNl > 0 && lastFence > firstNl) s = trimmed.Substring(firstNl + 1, lastFence - firstNl - 1).TrimEnd();
            }
            return s.TrimStart('\n');
        }
    }
}
