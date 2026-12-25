namespace Waffle
{
    using System;
    using System.Globalization;
    using System.Text;
    using System.Text.Json;
    using System.Text.Json.Nodes;

    /// <summary>
    /// Reads JSON that a model or another program wrote. Half of a surrogate pair is valid JSON when it is escaped, but no text can
    /// hold it, and reading it would throw where nobody expects it. It becomes U+FFFD instead.
    /// </summary>
    internal static class JsonText
    {
        internal static JsonDocument Parse(string json, JsonDocumentOptions options = default)
        {
            return JsonDocument.Parse(Clean(json), options);
        }

        // A name given twice keeps its last value, as when JSON is read into an object. JsonNode.Parse throws at first use.
        internal static JsonNode? Node(JsonElement element)
        {
            switch (element.ValueKind)
            {
                case JsonValueKind.Object:
                    JsonObject obj = new JsonObject();
                    foreach (JsonProperty p in element.EnumerateObject()) obj[p.Name] = Node(p.Value);
                    return obj;
                case JsonValueKind.Array:
                    JsonArray array = new JsonArray();
                    foreach (JsonElement item in element.EnumerateArray()) array.Add(Node(item));
                    return array;
                case JsonValueKind.Null:
                case JsonValueKind.Undefined:
                    return null;
                default:
                    return JsonValue.Create(element.Clone());
            }
        }

        internal static string Clean(string json)
        {
            ArgumentNullException.ThrowIfNull(json);
            StringBuilder? ret = null;
            int copied = 0;
            int i = 0;
            while (i < json.Length)
            {
                int length;
                char c = Unit(json, i, out length);
                if (!Char.IsSurrogate(c))
                {
                    i += length;
                    continue;
                }
                int next = 0;
                if (Char.IsHighSurrogate(c) && i + length < json.Length && Char.IsLowSurrogate(Unit(json, i + length, out next)))
                {
                    i += length + next;
                    continue;
                }
                ret ??= new StringBuilder(json.Length);
                ret.Append(json, copied, i - copied).Append(length == 1 ? "\uFFFD" : "\\uFFFD");
                i += length;
                copied = i;
            }
            return ret == null ? json : ret.Append(json, copied, json.Length - copied).ToString();
        }

        // The character at a place, which an escape can stand for, and how much text it takes.
        private static char Unit(string json, int at, out int length)
        {
            length = 1;
            if (json[at] != '\\' || at + 1 >= json.Length) return json[at];
            length = 2;
            ushort code;
            if (json[at + 1] != 'u' || at + 6 > json.Length || !UInt16.TryParse(json.AsSpan(at + 2, 4), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out code)) return ' ';
            length = 6;
            return (char)code;
        }
    }
}
