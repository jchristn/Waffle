namespace Waffle.Generators.Tools
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text.Json;
    using System.Text.RegularExpressions;
    using Waffle.Exceptions;
    using Waffle.Execution;
    using Waffle.Graders;

    /// <summary>
    /// toolCallMatch: compares the arguments of a tool call with the expected ones, as typed JSON to any depth. Args:
    /// <list type="bullet">
    /// <item><description>tool: the tool name.</description></item>
    /// <item><description>expected: a JSON object with the arguments, at least one.</description></item>
    /// <item><description>maxCalls: how many calls of the tool are allowed, 1 (default) to 100.</description></item>
    /// <item><description>loose: comma separated paths whose texts are compared without case and extra spaces.</description></item>
    /// <item><description>unordered: comma separated paths whose lists may be in any order.</description></item>
    /// </list>
    /// <para>A path joins property names with dots and leaves out list positions, for example recipient.name or
    /// parcels.label.</para>
    /// <para>Types count: 5 and "5" differ, 5 and 5.0 do not. A property that is null counts as left out. Everything the
    /// expected object does not name is wrong.</para>
    /// <para>Results: &lt;id&gt;.count (the tool was called, and not more than maxCalls times), &lt;id&gt;.&lt;name&gt;
    /// for each expected argument, and &lt;id&gt;.extra (no other arguments). When the tool was called several times, the
    /// call with the most right arguments is compared. CheckSpec.Turn limits the calls to one turn.</para>
    /// </summary>
    public class ToolCallMatchChecker : ICaseChecker
    {
        /// <summary>
        /// Checker name.
        /// </summary>
        public const string CheckerName = "toolCallMatch";

        private static readonly Regex _Spaces = new Regex(@"\s+", RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));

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
            string? tool;
            if (!args.TryGetValue("tool", out tool) || String.IsNullOrWhiteSpace(tool)) throw Invalid(context, "needs Args[\"tool\"]");
            int maxCalls = 1;
            string? max;
            if (args.TryGetValue("maxCalls", out max) && (!Int32.TryParse(max, NumberStyles.None, CultureInfo.InvariantCulture, out maxCalls) || maxCalls < 1 || maxCalls > 100))
                throw Invalid(context, "needs a maxCalls value from 1 to 100");
            HashSet<string> loose = Paths(args, "loose");
            HashSet<string> unordered = Paths(args, "unordered");

            using (JsonDocument expected = Expected(context, args))
            {
                Dictionary<string, JsonElement> want = Properties(expected.RootElement);
                List<string> names = want.Keys.ToList();
                if (names.Contains("count") || names.Contains("extra")) throw Invalid(context, "cannot compare an argument named count or extra, which are results of its own");
                List<ToolCallRecord> calls = context.Session.ToolCalls.Where(c => String.Equals(c.Name, tool, StringComparison.Ordinal) && (context.Check.Turn == null || c.Turn == context.Check.Turn.Value)).ToList();
                Dictionary<string, string?>? best = null;
                foreach (ToolCallRecord call in calls)
                {
                    Dictionary<string, string?>? found = Compare(call.ArgumentsJson, want, loose, unordered);
                    if (found != null && (best == null || found.Values.Count(v => v == null) > best.Values.Count(v => v == null))) best = found;
                }

                List<CheckResult> ret = new List<CheckResult>();
                string count = tool + " called " + calls.Count.ToString(CultureInfo.InvariantCulture) + " time(s)";
                ret.Add(CheckResults.Make(context.Check, context.Check.Id + ".count", calls.Count >= 1 && calls.Count <= maxCalls, "checker", calls.Count > maxCalls ? count + ", at most " + maxCalls.ToString(CultureInfo.InvariantCulture) + " expected" : count));
                foreach (string name in names.Append("extra"))
                {
                    string? difference = best != null ? best[name] : calls.Count < 1 ? tool + " was not called" : "the arguments of " + tool + " are not a JSON object";
                    ret.Add(CheckResults.Make(context.Check, context.Check.Id + "." + name, difference == null, "checker", difference ?? "as expected"));
                }
                return ret;
            }
        }

        /// <summary>
        /// Compare two JSON values with their types.
        /// </summary>
        /// <param name="actual">Value that was sent.</param>
        /// <param name="expected">Value that is right.</param>
        /// <param name="path">Path of the value: names joined with dots, without list positions. Not null.</param>
        /// <param name="loose">Paths whose texts are compared without case and extra spaces. Not null.</param>
        /// <param name="unordered">Paths whose lists may be in any order. Not null.</param>
        /// <returns>The first difference, or null when the values are equal.</returns>
        /// <exception cref="ArgumentNullException">A path or set is null.</exception>
        /// <exception cref="ArgumentException">A value is undefined, or a set holds null.</exception>
        public static string? Difference(JsonElement actual, JsonElement expected, string path, IReadOnlyCollection<string> loose, IReadOnlyCollection<string> unordered)
        {
            ArgumentNullException.ThrowIfNull(path);
            Guard.NoNulls(loose, nameof(loose));
            Guard.NoNulls(unordered, nameof(unordered));
            if (actual.ValueKind == JsonValueKind.Undefined) throw new ArgumentException("The value is undefined.", nameof(actual));
            if (expected.ValueKind == JsonValueKind.Undefined) throw new ArgumentException("The value is undefined.", nameof(expected));
            return Differ(actual, expected, path, new HashSet<string>(loose, StringComparer.Ordinal), new HashSet<string>(unordered, StringComparer.Ordinal));
        }

        private static string? Differ(JsonElement actual, JsonElement expected, string path, HashSet<string> loose, HashSet<string> unordered)
        {
            string wrong = path + " is " + Describe(actual) + ", expected " + Describe(expected);
            if (Kind(actual) != Kind(expected)) return wrong;
            switch (expected.ValueKind)
            {
                case JsonValueKind.Object:
                    {
                        Dictionary<string, JsonElement> got = Properties(actual);
                        Dictionary<string, JsonElement> want = Properties(expected);
                        foreach (KeyValuePair<string, JsonElement> p in want)
                        {
                            JsonElement value;
                            if (!got.TryGetValue(p.Key, out value)) return Join(path, p.Key) + " is missing";
                            string? difference = Differ(value, p.Value, Join(path, p.Key), loose, unordered);
                            if (difference != null) return difference;
                        }
                        string? extra = got.Keys.FirstOrDefault(k => !want.ContainsKey(k));
                        return extra == null ? null : Join(path, extra) + " was not asked for";
                    }
                case JsonValueKind.Array:
                    {
                        List<JsonElement> got = actual.EnumerateArray().ToList();
                        List<JsonElement> want = expected.EnumerateArray().ToList();
                        if (got.Count != want.Count) return path + " has " + got.Count.ToString(CultureInfo.InvariantCulture) + " item(s), expected " + want.Count.ToString(CultureInfo.InvariantCulture);
                        for (int i = 0; i < want.Count; i++)
                        {
                            if (!unordered.Contains(path))
                            {
                                string? difference = Differ(got[i], want[i], path, loose, unordered);
                                if (difference != null) return difference;
                                continue;
                            }
                            // Equality is transitive, so taking the first equal item never blocks a later one.
                            int at = got.FindIndex(g => Differ(g, want[i], path, loose, unordered) == null);
                            if (at < 0) return path + " has no item equal to " + Describe(want[i]);
                            got.RemoveAt(at);
                        }
                        return null;
                    }
                case JsonValueKind.Number:
                    return SameNumber(actual, expected) ? null : wrong;
                case JsonValueKind.String:
                    return String.Equals(Text(actual, path, loose), Text(expected, path, loose), StringComparison.Ordinal) ? null : wrong;
                default:
                    return actual.ValueKind == expected.ValueKind ? null : wrong;
            }
        }

        // Each expected argument, and "extra", to its difference or null. Null when the text is not a JSON object.
        private static Dictionary<string, string?>? Compare(string json, Dictionary<string, JsonElement> want, HashSet<string> loose, HashSet<string> unordered)
        {
            try
            {
                using (JsonDocument doc = JsonText.Parse(String.IsNullOrWhiteSpace(json) ? "{}" : json))
                {
                    if (doc.RootElement.ValueKind != JsonValueKind.Object) return null;
                    Dictionary<string, JsonElement> got = Properties(doc.RootElement);
                    Dictionary<string, string?> ret = new Dictionary<string, string?>(StringComparer.Ordinal);
                    foreach (KeyValuePair<string, JsonElement> p in want)
                    {
                        JsonElement value;
                        ret[p.Key] = got.TryGetValue(p.Key, out value) ? Differ(value, p.Value, p.Key, loose, unordered) : p.Key + " is missing";
                    }
                    List<string> extra = got.Keys.Where(k => !want.ContainsKey(k)).ToList();
                    ret["extra"] = extra.Count < 1 ? null : "not asked for: " + String.Join(", ", extra);
                    return ret;
                }
            }
            catch (JsonException)
            {
                return null;
            }
        }

        private static JsonDocument Expected(CheckerContext context, Dictionary<string, string> args)
        {
            string? json;
            JsonDocument? doc = null;
            if (args.TryGetValue("expected", out json) && json != null)
            {
                try
                {
                    doc = JsonText.Parse(json);
                }
                catch (JsonException)
                {
                    // Reported below, as for any other text that is not an object.
                }
            }
            if (doc != null && doc.RootElement.ValueKind == JsonValueKind.Object && Properties(doc.RootElement).Count > 0) return doc;
            doc?.Dispose();
            throw Invalid(context, "needs Args[\"expected\"], a JSON object with at least one argument");
        }

        private static GraderException Invalid(CheckerContext context, string problem)
        {
            return new GraderException(CheckerName + " check '" + context.Check.Id + "' " + problem + ".");
        }

        private static HashSet<string> Paths(Dictionary<string, string> args, string name)
        {
            string? value;
            args.TryGetValue(name, out value);
            return new HashSet<string>((value ?? "").Split(',').Select(p => p.Trim()).Where(p => p.Length > 0), StringComparer.Ordinal);
        }

        private static Dictionary<string, JsonElement> Properties(JsonElement value)
        {
            Dictionary<string, JsonElement> ret = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
            foreach (JsonProperty p in value.EnumerateObject())
            {
                if (p.Value.ValueKind == JsonValueKind.Null) ret.Remove(p.Name);
                else ret[p.Name] = p.Value;
            }
            return ret;
        }

        private static bool SameNumber(JsonElement a, JsonElement b)
        {
            decimal da;
            decimal db;
            if (a.TryGetDecimal(out da) && b.TryGetDecimal(out db)) return da == db;
            return a.GetDouble() == b.GetDouble();
        }

        private static string Text(JsonElement value, string path, HashSet<string> loose)
        {
            string text = value.GetString() ?? "";
            return loose.Contains(path) ? _Spaces.Replace(text, " ").Trim().ToLowerInvariant() : text;
        }

        private static string Join(string path, string name)
        {
            return path.Length < 1 ? name : path + "." + name;
        }

        private static string Kind(JsonElement value)
        {
            switch (value.ValueKind)
            {
                case JsonValueKind.Object: return "an object";
                case JsonValueKind.Array: return "a list";
                case JsonValueKind.String: return "text";
                case JsonValueKind.Number: return "number";
                case JsonValueKind.True:
                case JsonValueKind.False: return "yes or no";
                default: return "null";
            }
        }

        private static string Describe(JsonElement value)
        {
            string raw = value.GetRawText();
            if (raw.Length > 50) raw = raw.Substring(0, 47) + "...";
            return value.ValueKind == JsonValueKind.String || value.ValueKind == JsonValueKind.Number ? Kind(value) + " " + raw : raw;
        }
    }
}
