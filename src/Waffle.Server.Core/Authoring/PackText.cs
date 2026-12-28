namespace Waffle.Server.Core.Authoring
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text;
    using System.Text.Json;
    using System.Text.Json.Nodes;
    using Waffle.Packs;

    /// <summary>
    /// The text of a <c>waffle-pack.json</c>. Each change replaces one value and keeps every other character, so comments,
    /// order and layout survive. A document never changes: a change gives a new one.
    /// </summary>
    internal sealed class PackText
    {
        /// <summary>
        /// Highest version that the format allows.
        /// </summary>
        internal const int MaxVersion = 1000000;

        private const string _Tasks = "tasks";
        private static readonly string[] _Order = new string[] { "$schema", "schemaVersion", "id", "name", "version", "domain", "description", "environment", "fixture", "toolchain", "checks", "verdicts", _Tasks };
        private static readonly byte[] _Mark = new byte[] { 0xEF, 0xBB, 0xBF };
        private readonly byte[] _Bytes;
        private readonly bool _HasMark;
        private readonly List<PackSpan> _Fields = new List<PackSpan>();
        private readonly List<PackSpan> _Items = new List<PackSpan>();
        private int _Open = 0;
        private int _ListOpen = -1;

        /// <summary>
        /// The document as JSON.
        /// </summary>
        internal JsonElement Root { get; private set; }

        /// <summary>
        /// Tasks as JSON, in order. An entry can be something else than an object.
        /// </summary>
        internal IReadOnlyList<JsonElement> Tasks { get; private set; } = new List<JsonElement>();

        /// <summary>
        /// Version, or 0 when there is none.
        /// </summary>
        internal int Version
        {
            get { return Root.TryGetProperty("version", out JsonElement value) && value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out int ret) ? Math.Max(ret, 0) : 0; }
        }

        /// <summary>
        /// Whether a value besides the tasks has comments in it.
        /// </summary>
        internal bool HasComments
        {
            get { return _Fields.Any(f => f.HasComments && f.Name != _Tasks); }
        }

        /// <summary>
        /// The document as it is stored.
        /// </summary>
        internal byte[] Bytes
        {
            get { return _HasMark ? _Mark.Concat(_Bytes).ToArray() : _Bytes.ToArray(); }
        }

        private PackText(byte[] bytes, bool hasMark)
        {
            _Bytes = bytes;
            _HasMark = hasMark;
        }

        /// <summary>
        /// Read a document.
        /// </summary>
        /// <param name="content">Bytes.</param>
        /// <returns>Document, or null when it is no JSON object, or when its <c>tasks</c> are no list.</returns>
        internal static PackText? Parse(byte[] content)
        {
            Require.NotNull(content, nameof(content));
            bool mark = content.AsSpan().StartsWith(_Mark);
            PackText ret = new PackText(mark ? content.AsSpan(3).ToArray() : content.ToArray(), mark);
            try
            {
                // Bytes that are no text would change when they are written back.
                new UTF8Encoding(false, true).GetCharCount(ret._Bytes);
                using JsonDocument document = JsonDocument.Parse(ret._Bytes, new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
                ret.Root = document.RootElement.Clone();
                if (ret.Root.ValueKind != JsonValueKind.Object) return null;
                if (ret.Root.TryGetProperty(_Tasks, out JsonElement list))
                {
                    if (list.ValueKind != JsonValueKind.Array) return null;
                    ret.Tasks = list.EnumerateArray().ToList();
                }
                ret.Locate();
                return ret;
            }
            catch (Exception e) when (e is JsonException || e is DecoderFallbackException || e is InvalidOperationException)
            {
                return null;
            }
        }

        /// <summary>
        /// A document without tasks.
        /// </summary>
        /// <param name="id">Pack id.</param>
        /// <param name="name">Name.</param>
        /// <param name="folder">Folder with the starting files.</param>
        /// <returns>Document.</returns>
        internal static PackText Create(string id, string name, string folder)
        {
            JsonObject root = new JsonObject
            {
                ["schemaVersion"] = "1.0", ["id"] = Require.NotBlank(id, nameof(id)), ["name"] = Require.NotBlank(name, nameof(name)), ["version"] = 1,
                ["fixture"] = new JsonObject { ["path"] = Require.NotBlank(folder, nameof(folder)) }, [_Tasks] = new JsonArray()
            };
            return Parse(Encoding.UTF8.GetBytes(TestText.Print(root) + "\n"))!;
        }

        /// <summary>
        /// Whether the stored text of a task has comments.
        /// </summary>
        /// <param name="index">Task.</param>
        /// <returns>True when it has.</returns>
        internal bool TaskHasComments(int index)
        {
            return _Items[Require.Range(index, 0, _Items.Count - 1, nameof(index))].HasComments;
        }

        /// <summary>
        /// Another value for a field at the top.
        /// </summary>
        /// <param name="name">Field.</param>
        /// <param name="value">Value, or null to remove the field.</param>
        /// <returns>Document.</returns>
        internal PackText Set(string name, JsonNode? value)
        {
            Require.NotBlank(name, nameof(name));
            int index = _Fields.FindLastIndex(f => f.Name == name);
            if (value == null) return index < 0 ? this : Remove(_Fields, index);
            string text = Print(value, "  ");
            if (index >= 0) return Change(_Fields[index].ValueStart, _Fields[index].End, text);
            string field = "\"" + JsonEncodedText.Encode(name) + "\": " + text;
            int rank = Array.IndexOf(_Order, name);
            PackSpan? before = _Fields.LastOrDefault(f => Array.IndexOf(_Order, f.Name) >= 0 && Array.IndexOf(_Order, f.Name) < rank);
            if (before != null) return Change(before.End, before.End, "," + NewLine + "  " + field);
            return Change(_Open + 1, _Open + 1, NewLine + "  " + field + (_Fields.Count < 1 ? NewLine : ","));
        }

        /// <summary>
        /// Another task in the place of one.
        /// </summary>
        /// <param name="index">Task.</param>
        /// <param name="task">New task.</param>
        /// <returns>Document.</returns>
        internal PackText Replace(int index, JsonObject task)
        {
            Require.NotNull(task, nameof(task));
            PackSpan old = _Items[Require.Range(index, 0, _Items.Count - 1, nameof(index))];
            return Change(old.ValueStart, old.End, Print(task, IndentOf(old.Start)));
        }

        /// <summary>
        /// One more task at the end.
        /// </summary>
        /// <param name="task">Task.</param>
        /// <returns>Document.</returns>
        internal PackText Append(JsonObject task)
        {
            Require.NotNull(task, nameof(task));
            if (_ListOpen < 0) return Set(_Tasks, new JsonArray(task.DeepClone()));
            if (_Items.Count < 1) return Change(_ListOpen + 1, _ListOpen + 1, NewLine + "    " + Print(task, "    ") + NewLine + "  ");
            PackSpan last = _Items[_Items.Count - 1];
            string indent = IndentOf(last.Start);
            return Change(last.End, last.End, "," + NewLine + indent + Print(task, indent));
        }

        /// <summary>
        /// The document without a task.
        /// </summary>
        /// <param name="index">Task.</param>
        /// <returns>Document.</returns>
        internal PackText Remove(int index)
        {
            return Remove(_Items, Require.Range(index, 0, _Items.Count - 1, nameof(index)));
        }

        /// <summary>
        /// The tasks in another order. Comments between them stay where they are.
        /// </summary>
        /// <param name="order">Present place of each task, in the new order.</param>
        /// <returns>Document.</returns>
        internal PackText Reorder(IReadOnlyList<int> order)
        {
            Require.NotNull(order, nameof(order));
            if (order.Count != _Items.Count || order.Distinct().Count() != order.Count || order.Any(i => i < 0 || i >= _Items.Count)) throw new ArgumentException("The order must name every task once.", nameof(order));
            if (_Items.Count < 1) return this;
            StringBuilder text = new StringBuilder();
            for (int i = 0; i < _Items.Count; i++)
            {
                if (i > 0) text.Append(Slice(_Items[i - 1].End, _Items[i].Start));
                text.Append(Slice(_Items[order[i]].Start, _Items[order[i]].End));
            }
            return Change(_Items[0].Start, _Items[_Items.Count - 1].End, text.ToString());
        }

        /// <summary>
        /// The document with a version that is higher by 1. A version that is no number stays, and the validation says so.
        /// </summary>
        /// <returns>Document.</returns>
        internal PackText Raise()
        {
            PackSpan? version = _Fields.LastOrDefault(f => f.Name == "version");
            if (version == null) return Set("version", JsonValue.Create(1));
            if (!Root.TryGetProperty("version", out JsonElement value) || value.ValueKind != JsonValueKind.Number) return this;
            return Change(version.ValueStart, version.End, Math.Min(Version + 1, MaxVersion).ToString(CultureInfo.InvariantCulture));
        }

        private string NewLine
        {
            get { return Array.IndexOf(_Bytes, (byte)'\r') >= 0 ? "\r\n" : "\n"; }
        }

        private string Print(JsonNode value, string indent)
        {
            return TestText.Print(value).Replace("\n", NewLine + indent, StringComparison.Ordinal);
        }

        private string IndentOf(int start)
        {
            int from = start;
            while (from > 0 && (_Bytes[from - 1] == ' ' || _Bytes[from - 1] == '\t')) from--;
            return from == 0 || _Bytes[from - 1] == '\n' ? Slice(from, start) : "    ";
        }

        private PackText Remove(List<PackSpan> entries, int index)
        {
            int end = entries[index].End;
            int start = entries[index].Start;
            while (start > 0 && (_Bytes[start - 1] == ' ' || _Bytes[start - 1] == '\t')) start--;
            if (start > 0 && _Bytes[start - 1] == '\n') start--;
            if (start > 0 && _Bytes[start - 1] == '\r' && _Bytes[start] == '\n') start--;
            int comma = Comma(end);
            if (comma >= 0) return Change(start, comma + 1, Slice(end, comma));
            // The comma before the last entry goes too, because other readers of JSON refuse one at the end.
            comma = index < 1 ? -1 : Comma(entries[index - 1].End);
            if (comma < 0) return Change(start, end, "");
            return Change(comma, end, Slice(comma + 1, Math.Max(start, comma + 1)));
        }

        // The next comma, past white space and comments. -1 when something else comes first.
        private int Comma(int from)
        {
            int at = from;
            while (at < _Bytes.Length)
            {
                byte now = _Bytes[at];
                byte next = at + 1 < _Bytes.Length ? _Bytes[at + 1] : (byte)0;
                if (now == ' ' || now == '\t' || now == '\r' || now == '\n') at++;
                else if (now == '/' && next == '/') while (at < _Bytes.Length && _Bytes[at] != '\n' && _Bytes[at] != '\r') at++;
                else if (now == '/' && next == '*')
                {
                    at += 2;
                    while (at + 1 < _Bytes.Length && !(_Bytes[at] == '*' && _Bytes[at + 1] == '/')) at++;
                    at += 2;
                }
                else return now == ',' ? at : -1;
            }
            return -1;
        }

        private PackText Change(int start, int end, string text)
        {
            byte[] middle = Encoding.UTF8.GetBytes(text);
            byte[] bytes = new byte[start + middle.Length + _Bytes.Length - end];
            Array.Copy(_Bytes, bytes, start);
            middle.CopyTo(bytes, start);
            Array.Copy(_Bytes, end, bytes, start + middle.Length, _Bytes.Length - end);
            return Parse(_HasMark ? _Mark.Concat(bytes).ToArray() : bytes) ?? throw new InvalidOperationException("The changed pack document cannot be read.");
        }

        private string Slice(int start, int end)
        {
            return Encoding.UTF8.GetString(_Bytes, start, end - start);
        }

        // A name that is given twice counts the last time, as for JsonElement.
        private void Locate()
        {
            Utf8JsonReader reader = new Utf8JsonReader(_Bytes, new JsonReaderOptions { CommentHandling = JsonCommentHandling.Allow, AllowTrailingCommas = true });
            while (reader.Read() && reader.TokenType == JsonTokenType.Comment) continue;
            _Open = (int)reader.TokenStartIndex;
            string name = "";
            int start = 0;
            while (reader.Read() && reader.TokenType != JsonTokenType.EndObject)
            {
                if (reader.TokenType == JsonTokenType.Comment) continue;
                if (reader.TokenType == JsonTokenType.PropertyName)
                {
                    name = reader.GetString() ?? "";
                    start = (int)reader.TokenStartIndex;
                    continue;
                }
                int value = (int)reader.TokenStartIndex;
                bool comments = false;
                if (name == _Tasks && reader.TokenType == JsonTokenType.StartArray)
                {
                    _Items.Clear();
                    _ListOpen = value;
                    while (reader.Read() && reader.TokenType != JsonTokenType.EndArray)
                    {
                        if (reader.TokenType == JsonTokenType.Comment) continue;
                        int item = (int)reader.TokenStartIndex;
                        bool inside = Skip(ref reader);
                        comments |= inside;
                        _Items.Add(new PackSpan(null, item, item, (int)reader.BytesConsumed, inside));
                    }
                }
                else comments = Skip(ref reader);
                _Fields.Add(new PackSpan(name, start, value, (int)reader.BytesConsumed, comments));
            }
        }

        // Moves to the end of a value. True when there were comments in it.
        private static bool Skip(ref Utf8JsonReader reader)
        {
            bool ret = false;
            if (reader.TokenType != JsonTokenType.StartObject && reader.TokenType != JsonTokenType.StartArray) return ret;
            int depth = reader.CurrentDepth;
            while (reader.Read() && reader.CurrentDepth > depth) ret |= reader.TokenType == JsonTokenType.Comment;
            return ret;
        }
    }
}
