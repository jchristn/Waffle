namespace Waffle.Graders
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.Json;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Cases;
    using Waffle.Exceptions;

    /// <summary>
    /// Parses the response as JSON and validates it against GraderSpec.SchemaJson. The id prefix is the id of the
    /// first check spec, or "json" when there is none. Results: "&lt;prefix&gt;.parse" (the trimmed response is
    /// exactly one JSON value; a fenced block is accepted only when AllowFence is true; any prose fails),
    /// "&lt;prefix&gt;.required", "&lt;prefix&gt;.types", "&lt;prefix&gt;.enum", "&lt;prefix&gt;.additionalProperties"
    /// and "&lt;prefix&gt;.bounds" (array, number and string bounds and patterns). When parsing fails every other
    /// result fails with "not parsed". Thread safe (stateless).
    /// </summary>
    public class JsonSchemaGrader : IGrader
    {
        private static readonly string[] _Categories = new string[] { "required", "types", "enum", "additionalProperties", "bounds" };

        /// <inheritdoc />
        public string Type
        {
            get { return "jsonSchema"; }
        }

        /// <summary>
        /// Extract the JSON text from a response.
        /// </summary>
        /// <param name="text">Response.</param>
        /// <param name="allowFence">True to accept a single fenced block.</param>
        /// <param name="problem">Why extraction failed, or null.</param>
        /// <returns>JSON text, or null.</returns>
        public static string? ExtractJson(string text, bool allowFence, out string? problem)
        {
            ArgumentNullException.ThrowIfNull(text);
            problem = null;
            string t = (text ?? "").Trim();
            if (t.StartsWith("```", StringComparison.Ordinal) || t.StartsWith("~~~", StringComparison.Ordinal))
            {
                if (!allowFence) { problem = "JSON is inside a code fence, which the case forbids"; return null; }
                int nl = t.IndexOf('\n');
                int end = t.LastIndexOf("```", StringComparison.Ordinal);
                if (nl < 0 || end <= nl) { problem = "unterminated code fence"; return null; }
                t = t.Substring(nl + 1, end - nl - 1).Trim();
            }
            else if (!(t.StartsWith("{", StringComparison.Ordinal) || t.StartsWith("[", StringComparison.Ordinal)))
            {
                if (allowFence)
                {
                    int start = t.IndexOf("```", StringComparison.Ordinal);
                    if (start >= 0) { problem = "prose around the fenced JSON"; return null; }
                }
                problem = "response does not start with JSON";
                return null;
            }
            return t;
        }

        /// <inheritdoc />
        public Task<List<CheckResult>> GradeAsync(GradingContext context, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(context);
            if (String.IsNullOrEmpty(context.Spec.SchemaJson)) throw new GraderException("jsonSchema grader in case '" + context.Case.CaseId + "' needs SchemaJson.");
            CheckSpec spec = context.Spec.Checks.FirstOrDefault() ?? new CheckSpec { Id = "json" };
            string prefix = String.IsNullOrEmpty(spec.Id) ? "json" : spec.Id;
            List<CheckResult> ret = new List<CheckResult>();
            string? text = ResponseText.SelectText(context.Transcript, spec, context.Case);
            string? problem = null;
            string? json = text == null ? null : ExtractJson(text, context.Spec.AllowFence, out problem);
            if (text == null) problem = "no response";
            JsonDocument? doc = null;
            try
            {
                if (json != null)
                {
                    try
                    {
                        doc = JsonDocument.Parse(json);
                    }
                    catch (JsonException ex)
                    {
                        problem = "invalid JSON: " + ex.Message;
                    }
                }
                ret.Add(CheckResults.Make(spec, prefix + ".parse", doc != null, Type, doc != null ? "parsed" : problem));
                if (doc == null)
                {
                    foreach (string c in _Categories) ret.Add(CheckResults.Make(spec, prefix + "." + c, false, Type, "not parsed"));
                    return Task.FromResult(ret);
                }
                List<SchemaViolation> violations;
                try
                {
                    using (JsonDocument schema = JsonDocument.Parse(context.Spec.SchemaJson))
                    {
                        violations = JsonSchemaValidator.Validate(schema.RootElement, doc.RootElement);
                    }
                }
                catch (JsonException ex)
                {
                    throw new GraderException("Case '" + context.Case.CaseId + "' has an invalid SchemaJson: " + ex.Message, ex);
                }
                foreach (string c in _Categories)
                {
                    List<SchemaViolation> mine = violations.Where(x => x.Category == c).ToList();
                    ret.Add(CheckResults.Make(spec, prefix + "." + c, mine.Count == 0, Type, mine.Count == 0 ? "ok" : String.Join("; ", mine.Take(3).Select(x => x.Path + ": " + x.Message))));
                }
            }
            finally
            {
                if (doc != null) doc.Dispose();
            }
            return Task.FromResult(ret);
        }
    }
}
