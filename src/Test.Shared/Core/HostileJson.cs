namespace Test.Shared.Core
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.Json.Nodes;
    using System.Threading.Tasks;

    /// <summary>
    /// Damages a valid JSON document in every place, one at a time, and gives each version to a reader.
    /// </summary>
    public static class HostileJson
    {
        private const string _Mark = "@hostile@";

        /// <summary>
        /// Values no writer of the format would send, as JSON text.
        /// </summary>
        public static IReadOnlyList<string> Values { get; } = new List<string>
        {
            "null", "\"\"", "\" \"", "-1", "0", "1.5", "1e99", "1e400", "-9223372036854775808", "9223372036854775807", "9223372036854775808", "true", "[]", "{}", "[null]", "{\"a\":null}", "{\"a\":1,\"a\":2}", "\"NaN\"",
            "\"\\u0000\"", "\"\\ud800\"", "{\"\\ud800\":1}", "\"0001-01-01T00:00:00+14:00\"", "\"9999-12-31T23:59:59.9999999-14:00\"", String.Concat(Enumerable.Repeat("[", 100)) + String.Concat(Enumerable.Repeat("]", 100)), "\"" + new string('x', 70000) + "\""
        };

        /// <summary>
        /// Texts that are no document at all.
        /// </summary>
        public static IReadOnlyList<string> Texts { get; } = new List<string> { "", " ", "x", "{", "}", "[]", "[null]", "null", "1", "1e400", "\"\\ud800\"", "{}", "{\"\\ud800\":1}", "{\"a\":1,\"a\":2}", "\u0000", "\ud800", new string('[', 100000), "{\"a\":" + new string('[', 100000) };

        /// <summary>
        /// Give a reader every damaged version of a document. Places with the same names on the way to them count once.
        /// </summary>
        /// <param name="json">Valid document. Not null.</param>
        /// <param name="read">Reads a text, and gives back whether it was accepted. Throws nothing for text it refuses. Not null.</param>
        /// <returns>Number of versions that were refused.</returns>
        /// <exception cref="InvalidOperationException">The reader refused the valid document, or threw.</exception>
        public static async Task<int> AttackAsync(string json, Func<string, Task<bool>> read)
        {
            ArgumentNullException.ThrowIfNull(json);
            ArgumentNullException.ThrowIfNull(read);
            if (!await read(json).ConfigureAwait(false)) throw new InvalidOperationException("The valid document was refused.");
            JsonNode root = JsonNode.Parse(json) ?? throw new InvalidOperationException("The document is null.");
            Dictionary<string, string> versions = new Dictionary<string, string>(StringComparer.Ordinal);
            Damage(root, "$", root, versions, new HashSet<string>(StringComparer.Ordinal));
            foreach (string text in Texts) versions["text " + Short(text)] = text;
            int refused = 0;
            SortedDictionary<string, string> thrown = new SortedDictionary<string, string>(StringComparer.Ordinal);
            foreach (KeyValuePair<string, string> version in versions)
            {
                try
                {
                    if (!await read(version.Value).ConfigureAwait(false)) refused++;
                }
                catch (Exception ex)
                {
                    thrown[version.Key] = ex.GetType().Name + ": " + ex.Message;
                }
            }
            if (thrown.Count > 0)
                throw new InvalidOperationException(thrown.Count + " of " + versions.Count + " damaged versions threw: " + String.Join("; ", thrown.GroupBy(t => Short(t.Value), StringComparer.Ordinal).Take(8).Select(g => g.Key + " at " + String.Join(", ", g.Select(t => t.Key).Take(4)))));
            return refused;
        }

        private static void Damage(JsonNode node, string path, JsonNode root, Dictionary<string, string> versions, HashSet<string> seen)
        {
            if (node is JsonObject obj)
            {
                foreach (string name in obj.Select(p => p.Key).ToList())
                {
                    string at = path + "." + name;
                    if (!seen.Add(at)) continue;
                    JsonNode? before = obj[name];
                    if (before != null) Damage(before, at, root, versions, seen);
                    string valid = before == null ? "null" : before.ToJsonString();
                    obj[name] = _Mark;
                    Replace(root.ToJsonString(), at, versions);
                    versions[at + " twice"] = root.ToJsonString().Replace("\"" + _Mark + "\"", valid + ",\"" + name + "\":" + valid, StringComparison.Ordinal);
                    obj.Remove(name);
                    versions["without " + at] = root.ToJsonString();
                    obj[name] = before;
                }
            }
            else if (node is JsonArray array && array.Count > 0 && seen.Add(path + "[]"))
            {
                JsonNode? before = array[0];
                if (before != null) Damage(before, path + "[]", root, versions, seen);
                array[0] = _Mark;
                Replace(root.ToJsonString(), path + "[]", versions);
                array[0] = before;
            }
        }

        private static void Replace(string marked, string at, Dictionary<string, string> versions)
        {
            foreach (string value in Values) versions[at + " = " + Short(value)] = marked.Replace("\"" + _Mark + "\"", value, StringComparison.Ordinal);
        }

        private static string Short(string text)
        {
            return text.Length <= 160 ? text : text.Substring(0, 160) + "...";
        }
    }
}
