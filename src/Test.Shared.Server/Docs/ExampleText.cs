namespace Test.Shared.Server.Docs
{
    using System;
    using System.Linq;
    using System.Text;
    using System.Text.Encodings.Web;
    using System.Text.Json;
    using System.Text.Json.Nodes;

    /// <summary>
    /// Makes JSON fit for a document: indented, with short lists and texts.
    /// </summary>
    internal static class ExampleText
    {
        private const int _MaxText = 160;
        private const int _MaxLines = 6;
        private const int _Width = 130;
        private static readonly JsonSerializerOptions _Indented = new JsonSerializerOptions { WriteIndented = true, NewLine = "\n", Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

        /// <summary>
        /// Indent JSON without changing it.
        /// </summary>
        /// <param name="json">JSON.</param>
        /// <returns>JSON.</returns>
        public static string Indent(string json)
        {
            ArgumentNullException.ThrowIfNull(json);
            return JsonNode.Parse(json)!.ToJsonString(_Indented);
        }

        /// <summary>
        /// Shorten a response. Lists keep their first item, and long texts their beginning.
        /// </summary>
        /// <param name="text">Text of the response.</param>
        /// <returns>JSON, or the first lines when it is not JSON.</returns>
        public static string Shorten(string text)
        {
            ArgumentNullException.ThrowIfNull(text);
            string trimmed = text.TrimStart();
            if (!trimmed.StartsWith('{') && !trimmed.StartsWith('['))
            {
                string[] lines = text.TrimEnd().Split('\n');
                return String.Join("\n", lines.Take(6).Select(Cut)) + (lines.Length > 6 ? "\n..." : "");
            }
            JsonNode node = JsonNode.Parse(text)!;
            Shorten(node, 0);
            return Pack(node.ToJsonString(_Indented));
        }

        /// <summary>
        /// Put several fields on one line in records with many fields.
        /// </summary>
        private static string Pack(string json)
        {
            string[] lines = json.Split('\n');
            StringBuilder ret = new StringBuilder();
            for (int i = 0; i < lines.Length;)
            {
                int end = i;
                while (end < lines.Length && IsField(lines[end])) end++;
                if (end - i <= _MaxLines)
                {
                    end = Math.Max(end, i + 1);
                    for (; i < end; i++) ret.Append(lines[i]).Append('\n');
                    continue;
                }
                string indent = lines[i].Substring(0, lines[i].Length - lines[i].TrimStart().Length);
                string line = lines[i++];
                for (; i < end; i++)
                {
                    string field = lines[i].Trim();
                    if (line.Length + field.Length < _Width)
                    {
                        line += " " + field;
                        continue;
                    }
                    ret.Append(line).Append('\n');
                    line = indent + field;
                }
                ret.Append(line).Append('\n');
            }
            return ret.ToString().TrimEnd('\n');
        }

        private static bool IsField(string line)
        {
            string text = line.Trim();
            return text.StartsWith('"') && !text.EndsWith('{') && !text.EndsWith('[');
        }

        private static string Cut(string text)
        {
            if (text.Length <= _MaxText) return text;
            int end = Char.IsHighSurrogate(text[_MaxText - 1]) ? _MaxText - 1 : _MaxText;
            return text.Substring(0, end) + "...";
        }

        private static void Shorten(JsonNode? node, int depth)
        {
            if (node is JsonArray list)
            {
                int most = list.All(i => i is JsonValue) ? 4 : 1;
                while (list.Count > most) list.RemoveAt(list.Count - 1);
                for (int i = 0; i < list.Count; i++) Shorten(list, i, depth);
            }
            else if (node is JsonObject map)
            {
                int most = map.Count > 100 ? 1 : Int32.MaxValue;
                foreach (string name in map.Select(p => p.Key).ToList())
                {
                    if (map.Count > most && map.IndexOf(name) >= most) map.Remove(name);
                    else if (map[name] is JsonValue value && value.TryGetValue(out string? text)) map[name] = Cut(text);
                    else Shorten(map[name], depth + 1);
                }
            }
        }

        private static void Shorten(JsonArray list, int index, int depth)
        {
            if (list[index] is JsonValue value && value.TryGetValue(out string? text)) list[index] = Cut(text);
            else Shorten(list[index], depth + 1);
        }
    }
}
