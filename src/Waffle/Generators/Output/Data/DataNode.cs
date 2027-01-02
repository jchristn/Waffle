namespace Waffle.Generators.Output.Data
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text;
    using System.Text.Json;

    /// <summary>
    /// A value of JSON or YAML, whatever it was written in. Objects keep the order of their keys.
    /// </summary>
    internal sealed class DataNode
    {
        internal const string JsonMark = "$json";
        internal const string CsvMark = "$csv";

        internal DataKindEnum Kind { get; }
        // The text, the digits of a number, or true and false.
        internal string Value { get; }
        internal List<DataNode> Items { get; } = new List<DataNode>();
        internal List<KeyValuePair<string, DataNode>> Members { get; } = new List<KeyValuePair<string, DataNode>>();
        // Why readers of YAML disagree on what this value is, or null.
        internal string? Doubt { get; set; }
        // Keys that readers of YAML disagree on.
        internal List<string> DoubtfulKeys { get; } = new List<string>();

        private DataNode(DataKindEnum kind, string value)
        {
            Kind = kind;
            Value = value;
        }

        internal static DataNode Nothing()
        {
            return new DataNode(DataKindEnum.Null, "null");
        }

        internal static DataNode Bool(bool value)
        {
            return new DataNode(DataKindEnum.Boolean, value ? "true" : "false");
        }

        internal static DataNode Number(long value)
        {
            return new DataNode(DataKindEnum.Number, value.ToString(CultureInfo.InvariantCulture));
        }

        internal static DataNode Digits(string value)
        {
            ArgumentNullException.ThrowIfNull(value);
            return new DataNode(DataKindEnum.Number, value);
        }

        internal static DataNode Text(string value)
        {
            ArgumentNullException.ThrowIfNull(value);
            return new DataNode(DataKindEnum.Text, value);
        }

        internal static DataNode TextOrNull(string? value)
        {
            return value == null ? Nothing() : Text(value);
        }

        internal static DataNode List(IEnumerable<DataNode> items)
        {
            ArgumentNullException.ThrowIfNull(items);
            DataNode ret = new DataNode(DataKindEnum.List, "");
            ret.Items.AddRange(items);
            return ret;
        }

        internal static DataNode Texts(IEnumerable<string> items)
        {
            ArgumentNullException.ThrowIfNull(items);
            return List(items.Select(Text));
        }

        internal static DataNode Object()
        {
            return new DataNode(DataKindEnum.Object, "");
        }

        // Text that holds the JSON of a value. Only for what a check expects.
        internal static DataNode HoldsJson(DataNode value)
        {
            return Object().With(JsonMark, value);
        }

        internal DataNode With(string key, DataNode value)
        {
            ArgumentNullException.ThrowIfNull(key);
            ArgumentNullException.ThrowIfNull(value);
            Members.Add(new KeyValuePair<string, DataNode>(key, value));
            return this;
        }

        internal DataNode With(string key, string value)
        {
            return With(key, Text(value));
        }

        internal DataNode With(string key, long value)
        {
            return With(key, Number(value));
        }

        internal DataNode? Get(string key)
        {
            return Members.Where(m => m.Key == key).Select(m => m.Value).FirstOrDefault();
        }

        internal static DataNode Read(JsonElement e)
        {
            switch (e.ValueKind)
            {
                case JsonValueKind.Object:
                    DataNode o = Object();
                    foreach (JsonProperty p in e.EnumerateObject())
                    {
                        if (o.Get(p.Name) != null) throw new JsonException("the key \"" + p.Name + "\" stands twice in one object");
                        o.With(p.Name, Read(p.Value));
                    }
                    return o;
                case JsonValueKind.Array: return List(e.EnumerateArray().Select(Read));
                case JsonValueKind.String: return Text(e.GetString() ?? "");
                case JsonValueKind.Number: return Digits(e.GetRawText());
                case JsonValueKind.True: return Bool(true);
                case JsonValueKind.False: return Bool(false);
                default: return Nothing();
            }
        }

        internal static DataNode ReadJson(string text)
        {
            ArgumentNullException.ThrowIfNull(text);
            using (JsonDocument doc = JsonDocument.Parse(text)) return Read(doc.RootElement);
        }

        // On one line, or with two spaces for each level. Marked values become the text that they stand for.
        internal string ToJson(bool indented)
        {
            StringBuilder sb = new StringBuilder();
            Write(sb, indented ? 0 : -1);
            return sb.ToString();
        }

        internal static string Quote(string value)
        {
            ArgumentNullException.ThrowIfNull(value);
            StringBuilder sb = new StringBuilder("\"");
            foreach (char c in value)
            {
                if (c == '"' || c == '\\') sb.Append('\\').Append(c);
                else if (c == '\n') sb.Append("\\n");
                else if (c == '\t') sb.Append("\\t");
                else if (c == '\r') sb.Append("\\r");
                else if (c < ' ') sb.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                else sb.Append(c);
            }
            return sb.Append('"').ToString();
        }

        // The text that a marked value stands for, or null when it is not marked.
        internal string? Held()
        {
            if (Kind != DataKindEnum.Object || Members.Count != 1) return null;
            DataNode inner = Members[0].Value;
            if (Members[0].Key == JsonMark) return inner.ToJson(false);
            if (Members[0].Key != CsvMark) return null;
            return String.Join("\n", inner.Items.Select(r => String.Join(",", r.Items.Select(c => Cell(c.Held() ?? c.Value)))));
        }

        internal static string Cell(string value)
        {
            ArgumentNullException.ThrowIfNull(value);
            return value.IndexOfAny(new char[] { ',', '"', '\n' }) < 0 ? value : "\"" + value.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";
        }

        private void Write(StringBuilder sb, int depth)
        {
            string? held = Held();
            if (held != null) sb.Append(Quote(held));
            else if (Kind == DataKindEnum.Text) sb.Append(Quote(Value));
            else if (Kind == DataKindEnum.List || Kind == DataKindEnum.Object)
            {
                bool list = Kind == DataKindEnum.List;
                int count = list ? Items.Count : Members.Count;
                // A list of plain values stays on one line.
                bool broken = depth >= 0 && count > 0 && (!list || Items.Any(i => i.Kind == DataKindEnum.Object || i.Kind == DataKindEnum.List));
                sb.Append(list ? '[' : '{');
                for (int i = 0; i < count; i++)
                {
                    if (i > 0) sb.Append(broken ? "," : ", ");
                    if (broken) sb.Append('\n').Append(' ', depth * 2 + 2);
                    if (!list) sb.Append(Quote(Members[i].Key)).Append(": ");
                    (list ? Items[i] : Members[i].Value).Write(sb, depth < 0 ? -1 : depth + 1);
                }
                if (broken) sb.Append('\n').Append(' ', depth * 2);
                sb.Append(list ? ']' : '}');
            }
            else sb.Append(Value);
        }
    }
}
