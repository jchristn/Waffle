namespace Waffle.Generators.Output
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text.Json;
    using Waffle.Exceptions;
    using Waffle.Graders;

    /// <summary>
    /// Checker jsonValuesMatch: the JSON in the response (a code fence or surrounding prose is tolerated here; the
    /// shape is graded elsewhere) must equal Args["expected"]. Objects compare by key, arrays as multisets, strings
    /// case-insensitively after trimming, numbers numerically.
    /// </summary>
    public class JsonValuesMatchChecker : ICaseChecker
    {
        /// <inheritdoc />
        public string Name
        {
            get { return "jsonValuesMatch"; }
        }

        /// <inheritdoc />
        public List<CheckResult> Check(CheckerContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            string? expected = null;
            if (context.Check.Args == null || !context.Check.Args.TryGetValue("expected", out expected) || expected == null)
                throw new GraderException("jsonValuesMatch check '" + context.Check.Id + "' needs Args[\"expected\"].");
            string text = context.Response ?? "";
            int start = text.IndexOfAny(new char[] { '{', '[' });
            int end = Math.Max(text.LastIndexOf('}'), text.LastIndexOf(']'));
            if (start < 0 || end <= start) return One(context, false, "no JSON found");
            try
            {
                using (JsonDocument got = JsonDocument.Parse(text.Substring(start, end - start + 1)))
                using (JsonDocument want = JsonDocument.Parse(expected))
                {
                    string? diff = Compare(got.RootElement, want.RootElement, "$");
                    return One(context, diff == null, diff ?? "values match");
                }
            }
            catch (JsonException ex)
            {
                return One(context, false, "JSON does not parse: " + ex.Message);
            }
        }

        /// <summary>
        /// Compare two JSON values; null when equal, otherwise a description of the first difference.
        /// </summary>
        /// <param name="got">Actual value.</param>
        /// <param name="want">Expected value.</param>
        /// <param name="path">Path for messages.</param>
        /// <returns>Null or a difference.</returns>
        public static string? Compare(JsonElement got, JsonElement want, string path)
        {
            ArgumentNullException.ThrowIfNull(path);
            if (want.ValueKind == JsonValueKind.Object)
            {
                if (got.ValueKind != JsonValueKind.Object) return path + " is not an object";
                foreach (JsonProperty p in want.EnumerateObject())
                {
                    JsonElement g;
                    if (!got.TryGetProperty(p.Name, out g)) return path + "." + p.Name + " is missing";
                    string? d = Compare(g, p.Value, path + "." + p.Name);
                    if (d != null) return d;
                }
                return null;
            }
            if (want.ValueKind == JsonValueKind.Array)
            {
                if (got.ValueKind != JsonValueKind.Array) return path + " is not an array";
                List<JsonElement> remaining = got.EnumerateArray().ToList();
                if (remaining.Count != want.GetArrayLength()) return path + " has " + remaining.Count + " items, expected " + want.GetArrayLength();
                foreach (JsonElement w in want.EnumerateArray())
                {
                    int idx = remaining.FindIndex(g => Compare(g, w, path) == null);
                    if (idx < 0) return path + " has no item matching " + Short(w.GetRawText());
                    remaining.RemoveAt(idx);
                }
                return null;
            }
            if (want.ValueKind == JsonValueKind.Number)
            {
                double a;
                if (got.ValueKind == JsonValueKind.Number) a = got.GetDouble();
                else if (got.ValueKind != JsonValueKind.String || !Double.TryParse(got.GetString(), NumberStyles.Float, CultureInfo.InvariantCulture, out a)) return path + " is not a number";
                return Math.Abs(a - want.GetDouble()) < 1e-9 ? null : path + " is " + Short(got.GetRawText()) + ", expected " + want.GetRawText();
            }
            if (want.ValueKind == JsonValueKind.String)
            {
                string g = got.ValueKind == JsonValueKind.String ? (got.GetString() ?? "") : got.GetRawText();
                return String.Equals(g.Trim(), (want.GetString() ?? "").Trim(), StringComparison.OrdinalIgnoreCase) ? null : path + " is " + Short(got.GetRawText()) + ", expected " + want.GetRawText();
            }
            return got.ValueKind == want.ValueKind ? null : path + " is " + Short(got.GetRawText()) + ", expected " + want.GetRawText();
        }

        private static string Short(string s)
        {
            return s.Length > 60 ? s.Substring(0, 60) + "..." : s;
        }

        private static List<CheckResult> One(CheckerContext context, bool passed, string evidence)
        {
            return new List<CheckResult> { CheckResults.Make(context.Check, passed, "checker", evidence) };
        }
    }
}
