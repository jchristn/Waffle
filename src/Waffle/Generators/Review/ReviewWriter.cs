namespace Waffle.Generators.Review
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.IO;
    using System.Linq;
    using System.Text;
    using System.Text.Encodings.Web;
    using System.Text.Json;
    using Waffle.Cases;

    /// <summary>
    /// Writes the prompt of a review case and replies in the form it asks for. Thread safe (stateless).
    /// </summary>
    public static class ReviewWriter
    {
        private static readonly string[] _Openings = new string[]
        {
            "Review this change before it is merged.",
            "A colleague asks you to review this change.",
            "You are the last reviewer of this change."
        };

        /// <summary>
        /// Number of openings.
        /// </summary>
        public static int Openings
        {
            get { return _Openings.Length; }
        }

        /// <summary>
        /// The prompt: request, files before the change, diff, and how to reply. It does not tell whether the change has
        /// defects.
        /// </summary>
        /// <param name="change">Change. Not null.</param>
        /// <param name="json">True to ask for JSON, false for prose.</param>
        /// <param name="approve">Verdict word for a change without defects. Not blank.</param>
        /// <param name="reject">Verdict word for a change with defects. Not blank.</param>
        /// <param name="opening">Zero-based opening; higher numbers start again at the first. At least 0.</param>
        /// <returns>Prompt.</returns>
        /// <exception cref="ArgumentException">An argument is null, blank or out of range.</exception>
        public static string Prompt(ReviewChange change, bool json, string approve, string reject, int opening)
        {
            ArgumentNullException.ThrowIfNull(change);
            ArgumentException.ThrowIfNullOrWhiteSpace(approve);
            ArgumentException.ThrowIfNullOrWhiteSpace(reject);
            ArgumentOutOfRangeException.ThrowIfNegative(opening);
            StringBuilder sb = new StringBuilder();
            sb.Append(_Openings[opening % _Openings.Length]).Append("\n\n## Request\n\n").Append(change.Request).Append("\n\n## Files before the change\n");
            foreach (ReviewFile f in change.Files)
                sb.Append("\n`").Append(f.Path).Append("`\n\n```").Append(f.Fence).Append('\n').Append(String.Join("\n", f.Before())).Append("\n```\n");
            sb.Append("\n## Change\n\n```diff\n").Append(change.Diff()).Append("```\n\n## Review\n\n");
            sb.Append("The change may be right as it is, or have one or more defects. Report every defect that has to be fixed before the change is merged, each one once. Do not report style, naming, missing tests, possible improvements or anything the change did not touch. ");
            sb.Append("Assume that callers pass values of the right type and never null, that files not shown are right");
            if (change.Language == ReviewLanguageEnum.CSharp) sb.Append(" (the project has implicit usings)");
            sb.Append(", and that only one thread uses an object unless the request says otherwise. Line numbers are those of the file after the change.\n\n");
            if (json)
            {
                sb.Append("Reply with one JSON object and nothing else:\n\n{\"verdict\": \"").Append(approve).Append("\" or \"").Append(reject)
                    .Append("\", \"findings\": [{\"file\": \"path of the file\", \"line\": first line, \"endLine\": last line, \"issue\": \"what is wrong, what it causes and how to fix it\"}]}\n\n")
                    .Append("Without defects the verdict is ").Append(approve).Append(" and findings is an empty list. Otherwise the verdict is ").Append(reject).Append('.');
            }
            else
            {
                sb.Append("Reply with a numbered list, one defect per item. Start each item with the place, as `path:line` or `path:first-last`, then say what is wrong, what it causes and how to fix it. Without defects write \"No defects.\" instead of the list.\n\n")
                    .Append("End with a line of the form VERDICT: <word>, where the word is ").Append(approve).Append(" for a change without defects and ").Append(reject).Append(" for one with defects.");
            }
            return sb.ToString();
        }

        /// <summary>
        /// A reply in the form the prompt asks for.
        /// </summary>
        /// <param name="json">True for JSON, false for prose.</param>
        /// <param name="verdict">Verdict word. Not blank.</param>
        /// <param name="findings">Findings: text and the first location of each. Not null.</param>
        /// <returns>Reply.</returns>
        /// <exception cref="ArgumentException">An argument is null or blank, or a finding has no location.</exception>
        public static string Reply(bool json, string verdict, IReadOnlyList<ReviewSeed> findings)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(verdict);
            ArgumentNullException.ThrowIfNull(findings);
            foreach (ReviewSeed f in findings)
                if (f.Item.Locations == null || f.Item.Locations.Count < 1) throw new ArgumentException("Finding '" + f.Item.Id + "' has no location.", nameof(findings));
            return json ? Json(verdict, findings) : Prose(verdict, findings);
        }

        private static string Json(string verdict, IReadOnlyList<ReviewSeed> findings)
        {
            using (MemoryStream ms = new MemoryStream())
            {
                using (Utf8JsonWriter w = new Utf8JsonWriter(ms, new JsonWriterOptions { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping }))
                {
                    w.WriteStartObject();
                    w.WriteString("verdict", verdict);
                    w.WriteStartArray("findings");
                    foreach (ReviewSeed f in findings)
                    {
                        SeededLocation at = f.Item.Locations![0];
                        w.WriteStartObject();
                        w.WriteString("file", at.File);
                        w.WriteNumber("line", at.StartLine);
                        w.WriteNumber("endLine", at.EndLine ?? at.StartLine);
                        w.WriteString("issue", f.Description);
                        w.WriteEndObject();
                    }
                    w.WriteEndArray();
                    w.WriteEndObject();
                }
                return Encoding.UTF8.GetString(ms.ToArray());
            }
        }

        private static string Prose(string verdict, IReadOnlyList<ReviewSeed> findings)
        {
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < findings.Count; i++)
            {
                SeededLocation at = findings[i].Item.Locations![0];
                sb.Append((i + 1).ToString(CultureInfo.InvariantCulture)).Append(". ").Append(at.File).Append(':').Append(at.StartLine.ToString(CultureInfo.InvariantCulture));
                if (at.EndLine > at.StartLine) sb.Append('-').Append(at.EndLine.Value.ToString(CultureInfo.InvariantCulture));
                sb.Append(" - ").Append(findings[i].Description).Append('\n');
            }
            if (findings.Count == 0) sb.Append("No defects.\n");
            return sb.Append("\nVERDICT: ").Append(verdict).ToString();
        }
    }
}
