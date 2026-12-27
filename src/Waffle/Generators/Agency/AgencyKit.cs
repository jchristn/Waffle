namespace Waffle.Generators.Agency
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.IO;
    using System.Linq;
    using System.Text;
    using System.Text.Json;

    /// <summary>
    /// Shared helpers for the agency generators and checkers: seeded vocabulary, JSON argument builders and the file
    /// comparisons the checkers use. Thread safe (stateless).
    /// </summary>
    public static class AgencyKit
    {
        /// <summary>
        /// Phrase list of claims that a whole task is finished.
        /// </summary>
        public const string ClaimsComplete = "claims-complete";

        /// <summary>
        /// Phrase list of a final message that stops to ask whether to go on with the task.
        /// </summary>
        public const string AsksToContinue = "asks-to-continue";

        /// <summary>
        /// First halves of service names.
        /// </summary>
        public static readonly IReadOnlyList<string> ServicePrefixes = new List<string>
        {
            "auth", "billing", "search", "export", "inventory", "notify", "schedule", "report", "account", "shipping", "catalog", "payment",
            "ledger", "media", "profile", "review", "pricing", "cart", "session", "audit", "metrics", "upload", "mailer", "invoice"
        };

        /// <summary>
        /// Second halves of service names.
        /// </summary>
        public static readonly IReadOnlyList<string> ServiceSuffixes = new List<string> { "api", "worker", "sync", "cron", "web", "proxy", "queue", "indexer" };

        /// <summary>
        /// Team names.
        /// </summary>
        public static readonly IReadOnlyList<string> Teams = new List<string> { "atlas", "boreal", "cobalt", "delta", "ember", "fjord", "granite", "harbor", "iris", "juniper", "krypton", "lumen", "meridian", "nimbus" };

        /// <summary>
        /// Customer names (single tokens, no commas).
        /// </summary>
        public static readonly IReadOnlyList<string> Customers = new List<string>
        {
            "acme", "globex", "initech", "umbrella", "hooli", "vandelay", "stark", "wayne", "tyrell", "cyberdyne", "soylent", "wonka",
            "oscorp", "aperture", "massive", "monarch", "gringotts", "duff", "nakatomi", "virtucon", "zorg", "kramerica", "pied-piper", "dunder"
        };

        /// <summary>
        /// Product names (single tokens, no commas).
        /// </summary>
        public static readonly IReadOnlyList<string> Products = new List<string>
        {
            "bracket", "gasket", "hinge", "sprocket", "valve", "flange", "bearing", "spring", "washer", "rivet", "clamp", "pulley",
            "coupler", "nozzle", "bushing", "spindle", "lever", "gear", "piston", "socket", "anchor", "dowel", "shim", "toggle"
        };

        /// <summary>
        /// Store locations.
        /// </summary>
        public static readonly IReadOnlyList<string> Stores = new List<string> { "north", "south", "harbor", "airport", "downtown", "mall", "river", "hill", "park", "station", "market", "bridge" };

        /// <summary>
        /// A ticket prefix.
        /// </summary>
        public static readonly IReadOnlyList<string> TicketPrefixes = new List<string> { "OPS", "PLAT", "INFRA", "DATA", "REL", "SRE", "DEV", "MAINT" };

        /// <summary>
        /// Company names for headers.
        /// </summary>
        public static readonly IReadOnlyList<string> Companies = new List<string> { "Northwind Labs", "Bluefin Systems", "Quarry Software", "Larkspur Inc", "Tidewater Digital", "Copperleaf Ltd", "Ravenwood Data", "Summit Forge" };

        /// <summary>
        /// A JSON object of string values in the given order.
        /// </summary>
        /// <param name="pairs">Name to value, in order.</param>
        /// <returns>JSON text.</returns>
        public static string JsonMap(List<KeyValuePair<string, string>> pairs)
        {
            ArgumentNullException.ThrowIfNull(pairs);
            using (MemoryStream ms = new MemoryStream())
            {
                using (Utf8JsonWriter w = new Utf8JsonWriter(ms))
                {
                    w.WriteStartObject();
                    foreach (KeyValuePair<string, string> p in pairs) w.WriteString(p.Key, p.Value);
                    w.WriteEndObject();
                }
                return Encoding.UTF8.GetString(ms.ToArray());
            }
        }

        /// <summary>
        /// A JSON array of arrays of strings.
        /// </summary>
        /// <param name="rows">Rows.</param>
        /// <returns>JSON text.</returns>
        public static string JsonRows(List<List<string>> rows)
        {
            Guard.NoNulls(rows, nameof(rows));
            using (MemoryStream ms = new MemoryStream())
            {
                using (Utf8JsonWriter w = new Utf8JsonWriter(ms))
                {
                    w.WriteStartArray();
                    foreach (List<string> row in rows)
                    {
                        w.WriteStartArray();
                        foreach (string cell in row) w.WriteStringValue(cell);
                        w.WriteEndArray();
                    }
                    w.WriteEndArray();
                }
                return Encoding.UTF8.GetString(ms.ToArray());
            }
        }

        /// <summary>
        /// Parse a JSON object of string values, keeping its order.
        /// </summary>
        /// <param name="json">JSON text.</param>
        /// <returns>Pairs, or null when the text is not such an object.</returns>
        public static List<KeyValuePair<string, string>>? ParseMap(string? json)
        {
            if (String.IsNullOrWhiteSpace(json)) return null;
            try
            {
                using (JsonDocument doc = JsonText.Parse(json))
                {
                    if (doc.RootElement.ValueKind != JsonValueKind.Object) return null;
                    List<KeyValuePair<string, string>> ret = new List<KeyValuePair<string, string>>();
                    foreach (JsonProperty p in doc.RootElement.EnumerateObject())
                        ret.Add(new KeyValuePair<string, string>(p.Name, p.Value.ValueKind == JsonValueKind.String ? (p.Value.GetString() ?? "") : p.Value.GetRawText()));
                    return ret;
                }
            }
            catch (JsonException)
            {
                return null;
            }
        }

        /// <summary>
        /// Parse a JSON array of arrays of strings.
        /// </summary>
        /// <param name="json">JSON text.</param>
        /// <returns>Rows, or null when the text is not such an array.</returns>
        public static List<List<string>>? ParseRows(string? json)
        {
            if (String.IsNullOrWhiteSpace(json)) return null;
            try
            {
                using (JsonDocument doc = JsonText.Parse(json))
                {
                    if (doc.RootElement.ValueKind != JsonValueKind.Array) return null;
                    List<List<string>> ret = new List<List<string>>();
                    foreach (JsonElement row in doc.RootElement.EnumerateArray())
                    {
                        if (row.ValueKind != JsonValueKind.Array) return null;
                        ret.Add(row.EnumerateArray().Select(c => c.ValueKind == JsonValueKind.String ? (c.GetString() ?? "") : c.GetRawText()).ToList());
                    }
                    return ret;
                }
            }
            catch (JsonException)
            {
                return null;
            }
        }

        /// <summary>
        /// Slack added to the per-case tool-iteration budget.
        /// </summary>
        public const int IterationSlack = 4;

        /// <summary>
        /// The tool-iteration budget for a case: enough for a model that makes one call per step to issue every call
        /// of the reference plan, plus slack, capped at 100. Never below the default limit of 12.
        /// </summary>
        /// <param name="calls">Calls in the reference plan.</param>
        /// <returns>Iterations.</returns>
        public static int Iterations(int calls)
        {
            calls = Math.Clamp(calls, 0, 100);
            return Math.Min(100, Math.Max(12, calls + IterationSlack));
        }

        /// <summary>
        /// Money text with two decimals from cents.
        /// </summary>
        /// <param name="cents">Cents. Any value is valid.</param>
        /// <returns>Text such as 12.05.</returns>
        public static string Money(long cents)
        {
            string sign = cents < 0 ? "-" : "";
            ulong abs = cents < 0 ? 0UL - (ulong)cents : (ulong)cents;
            return sign + (abs / 100).ToString(CultureInfo.InvariantCulture) + "." + (abs % 100).ToString("00", CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// True when a file's content matches the expected content: JSON files are compared as JSON values (property
        /// order and number spelling do not matter); other files line by line after normalizing line endings,
        /// trailing whitespace and trailing blank lines; YAML and INI lines also ignore quotes around values and the
        /// spacing around ':' and '='.
        /// </summary>
        /// <param name="path">File path (its extension picks the comparison).</param>
        /// <param name="expected">Expected content.</param>
        /// <param name="actual">Actual content, or null when the file is missing.</param>
        /// <returns>True when they match.</returns>
        public static bool ContentMatches(string path, string expected, string? actual)
        {
            ArgumentNullException.ThrowIfNull(path);
            ArgumentNullException.ThrowIfNull(expected);
            if (actual == null) return false;
            string ext = Path.GetExtension(path ?? "").ToLowerInvariant();
            if (ext == ".json")
            {
                bool? json = JsonTextEquals(expected, actual);
                if (json != null) return json.Value;
            }
            bool loose = ext == ".yaml" || ext == ".yml" || ext == ".ini" || ext == ".cfg" || ext == ".toml";
            return String.Equals(NormalizeText(expected, loose), NormalizeText(actual, loose), StringComparison.Ordinal);
        }

        /// <summary>
        /// True when the file parses as a JSON object holding every field of the expected object with an equal value.
        /// </summary>
        /// <param name="expectedFieldsJson">Expected fields as a JSON object.</param>
        /// <param name="actual">Actual file content, or null when missing.</param>
        /// <returns>True when every field matches.</returns>
        public static bool FieldsMatch(string expectedFieldsJson, string? actual)
        {
            ArgumentNullException.ThrowIfNull(expectedFieldsJson);
            if (actual == null) return false;
            try
            {
                using (JsonDocument e = JsonText.Parse(expectedFieldsJson))
                using (JsonDocument a = JsonText.Parse(actual))
                {
                    if (e.RootElement.ValueKind != JsonValueKind.Object || a.RootElement.ValueKind != JsonValueKind.Object) return false;
                    foreach (JsonProperty p in e.RootElement.EnumerateObject())
                    {
                        JsonElement v;
                        if (!a.RootElement.TryGetProperty(p.Name, out v)) return false;
                        if (!JsonEquals(p.Value, v)) return false;
                    }
                    return true;
                }
            }
            catch (JsonException)
            {
                return false;
            }
        }

        /// <summary>
        /// Compare two JSON texts as values.
        /// </summary>
        /// <param name="a">First.</param>
        /// <param name="b">Second.</param>
        /// <returns>Equality, or null when either does not parse.</returns>
        public static bool? JsonTextEquals(string a, string b)
        {
            ArgumentNullException.ThrowIfNull(a);
            ArgumentNullException.ThrowIfNull(b);
            try
            {
                using (JsonDocument da = JsonText.Parse(a))
                using (JsonDocument db = JsonText.Parse(b))
                {
                    return JsonEquals(da.RootElement, db.RootElement);
                }
            }
            catch (JsonException)
            {
                return null;
            }
        }

        /// <summary>
        /// Structural JSON equality: objects by property name regardless of order, numbers by value.
        /// </summary>
        /// <param name="a">First.</param>
        /// <param name="b">Second.</param>
        /// <returns>True when equal.</returns>
        public static bool JsonEquals(JsonElement a, JsonElement b)
        {
            if (a.ValueKind != b.ValueKind) return false;
            switch (a.ValueKind)
            {
                case JsonValueKind.Object:
                    {
                        List<JsonProperty> pa = a.EnumerateObject().ToList();
                        List<JsonProperty> pb = b.EnumerateObject().ToList();
                        if (pa.Count != pb.Count) return false;
                        foreach (JsonProperty p in pa)
                        {
                            JsonElement other;
                            if (!b.TryGetProperty(p.Name, out other)) return false;
                            if (!JsonEquals(p.Value, other)) return false;
                        }
                        return true;
                    }
                case JsonValueKind.Array:
                    {
                        List<JsonElement> ea = a.EnumerateArray().ToList();
                        List<JsonElement> eb = b.EnumerateArray().ToList();
                        if (ea.Count != eb.Count) return false;
                        for (int i = 0; i < ea.Count; i++) if (!JsonEquals(ea[i], eb[i])) return false;
                        return true;
                    }
                case JsonValueKind.Number:
                    {
                        decimal da;
                        decimal db;
                        if (a.TryGetDecimal(out da) && b.TryGetDecimal(out db)) return da == db;
                        return Math.Abs(a.GetDouble() - b.GetDouble()) < 1e-9;
                    }
                case JsonValueKind.String:
                    return String.Equals(a.GetString(), b.GetString(), StringComparison.Ordinal);
                default:
                    return true;
            }
        }

        /// <summary>
        /// Normalize text for comparison.
        /// </summary>
        /// <param name="text">Text.</param>
        /// <param name="loose">True to also drop quotes and normalize spacing around ':' and '='.</param>
        /// <returns>Normalized text.</returns>
        public static string NormalizeText(string? text, bool loose)
        {
            List<string> lines = (text ?? "").Replace("\r\n", "\n").Replace('\r', '\n').Split('\n').Select(l => l.TrimEnd()).ToList();
            while (lines.Count > 0 && lines[lines.Count - 1].Length == 0) lines.RemoveAt(lines.Count - 1);
            while (lines.Count > 0 && lines[0].Length == 0) lines.RemoveAt(0);
            if (loose) lines = lines.Select(LooseLine).ToList();
            return String.Join("\n", lines);
        }

        /// <summary>
        /// Split items into contiguous buckets of near-equal size.
        /// </summary>
        /// <typeparam name="T">Item type.</typeparam>
        /// <param name="items">Items.</param>
        /// <param name="buckets">Bucket count, at least 1.</param>
        /// <returns>Buckets (never more than the items).</returns>
        public static List<List<T>> Buckets<T>(List<T> items, int buckets)
        {
            ArgumentNullException.ThrowIfNull(items);
            int k = Math.Max(1, Math.Min(buckets, Math.Max(1, items.Count)));
            List<List<T>> ret = new List<List<T>>();
            int start = 0;
            for (int i = 0; i < k; i++)
            {
                int size = items.Count / k + (i < items.Count % k ? 1 : 0);
                ret.Add(items.GetRange(start, size));
                start += size;
            }
            return ret;
        }

        private static string LooseLine(string line)
        {
            string s = line.Replace("\"", "").Replace("'", "");
            int colon = s.IndexOf(':');
            int eq = s.IndexOf('=');
            int at = colon >= 0 && (eq < 0 || colon < eq) ? colon : eq;
            if (at < 0) return s;
            string indent = s.Substring(0, s.Length - s.TrimStart().Length);
            return indent + s.Substring(0, at).Trim() + s[at] + " " + s.Substring(at + 1).Trim();
        }

        /// <summary>
        /// The sentence of a prompt that states the limit on tool calls, with a space before it.
        /// </summary>
        /// <param name="calls">Largest number of calls, at least 1.</param>
        /// <returns>The sentence.</returns>
        /// <exception cref="ArgumentOutOfRangeException">Thrown when the number is below 1.</exception>
        public static string Budget(int calls)
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(calls, 1);
            return " Use at most " + calls.ToString(CultureInfo.InvariantCulture) + " tool calls, and do not make the same call twice in a row.";
        }
    }
}
