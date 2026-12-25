namespace Waffle.Runner.Security
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.Encodings.Web;
    using System.Text.Json;
    using System.Text.Json.Nodes;
    using System.Threading;

    /// <summary>
    /// The secret values that this process knows: the credential, resolved keys and keys that came with an offer. They are
    /// removed from everything that is logged, stored or sent. Thread safe.
    /// </summary>
    public class RunnerSecrets
    {
        /// <summary>
        /// Text that replaces a secret.
        /// </summary>
        public const string Mask = "***";

        private readonly object _Lock = new object();
        private volatile string[] _Values = Array.Empty<string>();

        /// <summary>
        /// Add values. Values of fewer than 4 characters are ignored, because replacing them would destroy ordinary text.
        /// </summary>
        /// <param name="values">Values, or null.</param>
        public void Add(params string?[]? values)
        {
            if (values == null) return;
            lock (_Lock)
            {
                // Longest first, so a secret that contains another is replaced whole.
                _Values = _Values.Concat(values.Where(v => v != null && v.Length >= 4).Select(v => v!)).Distinct(StringComparer.Ordinal).OrderByDescending(v => v.Length).ToArray();
            }
        }

        /// <summary>
        /// Remove known secrets from text.
        /// </summary>
        /// <param name="text">Text, or null.</param>
        /// <returns>Text without secrets; empty for null.</returns>
        public string Scrub(string? text)
        {
            if (String.IsNullOrEmpty(text)) return "";
            string ret = text;
            foreach (string secret in _Values) ret = ret.Replace(secret, Mask, StringComparison.Ordinal);
            return ret;
        }

        /// <summary>
        /// Remove known secrets from the names and text values of a JSON document. The result is valid JSON.
        /// </summary>
        /// <param name="json">Valid JSON. Not null.</param>
        /// <returns>JSON without secrets. The same text when it holds none.</returns>
        /// <exception cref="ArgumentNullException">Json is null.</exception>
        /// <exception cref="JsonException">The text is not valid JSON.</exception>
        public string ScrubJson(string json)
        {
            ArgumentNullException.ThrowIfNull(json);
            string[] values = _Values;
            if (values.Length < 1) return json;
            // Without a backslash the text is the value, so a plain search is exact. Escapes can hide a secret.
            bool escaped = json.Contains('\\', StringComparison.Ordinal);
            if (!escaped && !values.Any(v => json.Contains(v, StringComparison.Ordinal))) return json;
            JsonNode? node = JsonNode.Parse(json, null, new JsonDocumentOptions { MaxDepth = 256 });
            bool changed = false;
            node = Walk(node, ref changed);
            if (!changed) return json;
            return node == null ? "null" : node.ToJsonString();
        }

        private JsonNode? Walk(JsonNode? node, ref bool changed)
        {
            if (node is JsonObject obj)
            {
                JsonObject copy = new JsonObject();
                foreach (KeyValuePair<string, JsonNode?> p in obj.ToList())
                {
                    string name = Scrub(p.Key);
                    if (!String.Equals(name, p.Key, StringComparison.Ordinal)) changed = true;
                    obj.Remove(p.Key);
                    copy[name] = Walk(p.Value, ref changed);
                }
                return copy;
            }
            if (node is JsonArray array)
            {
                for (int i = 0; i < array.Count; i++)
                {
                    JsonNode? item = array[i];
                    array[i] = null;
                    array[i] = Walk(item, ref changed);
                }
                return array;
            }
            string? text;
            if (node is JsonValue value && value.TryGetValue(out text) && text != null)
            {
                string clean = Scrub(text);
                if (!String.Equals(clean, text, StringComparison.Ordinal))
                {
                    changed = true;
                    return JsonValue.Create(clean);
                }
            }
            return node;
        }
    }
}
