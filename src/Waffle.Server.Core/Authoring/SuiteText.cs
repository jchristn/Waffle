namespace Waffle.Server.Core.Authoring
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text;
    using System.Text.Json;
    using System.Text.Json.Nodes;

    /// <summary>
    /// The text of a suite document. It changes one template and the version, and keeps every other character, so comments
    /// and the layout of an uploaded file survive.
    /// </summary>
    internal sealed class SuiteText
    {
        private const string _Indent = "    ";
        private readonly byte[] _Bytes;
        private int _ListStart = -1;
        private int _VersionStart = -1;
        private int _VersionEnd = -1;

        /// <summary>
        /// Path in the suite.
        /// </summary>
        internal string Path { get; }

        /// <summary>
        /// Suite id in the document, or empty text.
        /// </summary>
        internal string SuiteId { get; private set; } = "";

        /// <summary>
        /// Version, or 0 when there is none.
        /// </summary>
        internal int Version { get; private set; } = 0;

        /// <summary>
        /// Dimension, or empty text.
        /// </summary>
        internal string Dimension { get; private set; } = "";

        /// <summary>
        /// Templates in the order of the document.
        /// </summary>
        internal List<StoredTest> Tests { get; } = new List<StoredTest>();

        private SuiteText(string path, byte[] bytes)
        {
            Path = path;
            _Bytes = bytes;
        }

        /// <summary>
        /// Whether the loader reads a file of a suite as a suite document.
        /// </summary>
        /// <param name="path">Path.</param>
        /// <returns>True for a document, false for a fixture, a corpus and the phrase lists.</returns>
        internal static bool IsDocument(string path)
        {
            Require.NotNull(path, nameof(path));
            return path != Suites.SuiteLoader.PhrasesFile && !path.StartsWith("corpora/", StringComparison.Ordinal) && !path.StartsWith("fixtures/", StringComparison.Ordinal) && !path.Contains("/fixtures/", StringComparison.Ordinal);
        }

        /// <summary>
        /// Read a document. Templates that are wrong are kept, so that they can be repaired.
        /// </summary>
        /// <param name="path">Path.</param>
        /// <param name="content">Text.</param>
        /// <returns>Document, or null when the text is no JSON object with a list of templates.</returns>
        internal static SuiteText? Parse(string path, string content)
        {
            Require.NotNull(path, nameof(path));
            Require.NotNull(content, nameof(content));
            SuiteText ret = new SuiteText(path, Encoding.UTF8.GetBytes(content));
            try
            {
                using JsonDocument document = JsonDocument.Parse(content, new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
                JsonElement root = document.RootElement.Clone();
                if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("templates", out JsonElement list) || list.ValueKind != JsonValueKind.Array) return null;
                ret.SuiteId = TestText.Plain(root, "id") ?? "";
                ret.Dimension = TestText.Plain(root, "dimension") ?? "";
                if (root.TryGetProperty("version", out JsonElement version) && version.ValueKind == JsonValueKind.Number && version.TryGetInt32(out int number)) ret.Version = Math.Max(number, 0);
                ret.Locate(list.EnumerateArray().ToList());
            }
            catch (JsonException)
            {
                return null;
            }
            return ret;
        }

        /// <summary>
        /// A new document with one test.
        /// </summary>
        /// <param name="suiteId">Suite id.</param>
        /// <param name="dimension">Dimension.</param>
        /// <param name="test">Template.</param>
        /// <returns>Text.</returns>
        internal static string Create(string suiteId, string dimension, JsonObject test)
        {
            Require.NotBlank(suiteId, nameof(suiteId));
            Require.NotBlank(dimension, nameof(dimension));
            Require.NotNull(test, nameof(test));
            return TestText.Print(new JsonObject { ["schemaVersion"] = 1, ["id"] = suiteId, ["version"] = 1, ["dimension"] = dimension, ["templates"] = new JsonArray(test.DeepClone()) }) + "\n";
        }

        /// <summary>
        /// The text with another template in the place of one.
        /// </summary>
        /// <param name="old">Template of this document.</param>
        /// <param name="test">New template.</param>
        /// <returns>Text with a version that is higher by 1.</returns>
        internal string Replace(StoredTest old, JsonObject test)
        {
            Require.NotNull(old, nameof(old));
            Require.NotNull(test, nameof(test));
            return Change(old.Start, old.End, Print(test, IndentOf(old.Start)));
        }

        /// <summary>
        /// The text with one more template at the end.
        /// </summary>
        /// <param name="test">New template.</param>
        /// <returns>Text with a version that is higher by 1.</returns>
        internal string Append(JsonObject test)
        {
            Require.NotNull(test, nameof(test));
            if (Tests.Count < 1) return Change(_ListStart + 1, _ListStart + 1, NewLine + _Indent + Print(test, _Indent) + NewLine + "  ");
            StoredTest last = Tests[Tests.Count - 1];
            string indent = IndentOf(last.Start);
            return Change(last.End, last.End, "," + NewLine + indent + Print(test, indent));
        }

        /// <summary>
        /// The text without a template.
        /// </summary>
        /// <param name="old">Template of this document.</param>
        /// <returns>Text with a version that is higher by 1.</returns>
        internal string Remove(StoredTest old)
        {
            Require.NotNull(old, nameof(old));
            int start = old.Start;
            while (start > 0 && (_Bytes[start - 1] == ' ' || _Bytes[start - 1] == '\t')) start--;
            if (start > 0 && _Bytes[start - 1] == '\n') start--;
            if (start > 0 && _Bytes[start - 1] == '\r' && _Bytes[start] == '\n') start--;
            int comma = Comma(old.End);
            if (comma >= 0) return Change(start, comma + 1, Encoding.UTF8.GetString(_Bytes, old.End, comma - old.End));
            // The comma before the last template goes too, because other readers of JSON refuse one at the end.
            comma = old.Index < 1 ? -1 : Comma(Tests[old.Index - 1].End);
            if (comma < 0) return Change(start, old.End, "");
            int kept = Math.Max(start, comma + 1);
            return Change(comma, old.End, Encoding.UTF8.GetString(_Bytes, comma + 1, kept - comma - 1));
        }

        private string NewLine
        {
            get { return Array.IndexOf(_Bytes, (byte)'\r') >= 0 ? "\r\n" : "\n"; }
        }

        private static bool IsBlank(byte value)
        {
            return value == ' ' || value == '\t' || value == '\r' || value == '\n';
        }

        private string Print(JsonObject test, string indent)
        {
            return TestText.Print(test).Replace("\n", NewLine + indent, StringComparison.Ordinal);
        }

        private string IndentOf(int start)
        {
            int from = start;
            while (from > 0 && (_Bytes[from - 1] == ' ' || _Bytes[from - 1] == '\t')) from--;
            return from == 0 || _Bytes[from - 1] == '\n' ? Encoding.UTF8.GetString(_Bytes, from, start - from) : _Indent;
        }

        // The next comma, past white space and comments. -1 when something else comes first.
        private int Comma(int from)
        {
            int at = from;
            while (at < _Bytes.Length)
            {
                if (IsBlank(_Bytes[at])) at++;
                else if (_Bytes[at] == '/' && at + 1 < _Bytes.Length && _Bytes[at + 1] == '/') while (at < _Bytes.Length && _Bytes[at] != '\n' && _Bytes[at] != '\r') at++;
                else if (_Bytes[at] == '/' && at + 1 < _Bytes.Length && _Bytes[at + 1] == '*')
                {
                    at += 2;
                    while (at + 1 < _Bytes.Length && !(_Bytes[at] == '*' && _Bytes[at + 1] == '/')) at++;
                    at += 2;
                }
                else return _Bytes[at] == ',' ? at : -1;
            }
            return -1;
        }

        private string Change(int start, int end, string text)
        {
            string version = Math.Min((long)Version + 1, int.MaxValue).ToString(CultureInfo.InvariantCulture);
            StringBuilder ret = new StringBuilder();
            bool raise = _VersionStart >= 0;
            bool before = raise && _VersionStart < start;
            if (before) ret.Append(Slice(0, _VersionStart)).Append(version).Append(Slice(_VersionEnd, start));
            else ret.Append(Slice(0, start));
            ret.Append(text);
            if (raise && !before) ret.Append(Slice(end, _VersionStart)).Append(version).Append(Slice(_VersionEnd, _Bytes.Length));
            else ret.Append(Slice(end, _Bytes.Length));
            return ret.ToString();
        }

        private string Slice(int start, int end)
        {
            return Encoding.UTF8.GetString(_Bytes, start, end - start);
        }

        // Finds the bytes of the list, of each template and of the version. A name that is given twice counts the last time, as for the loader.
        private void Locate(List<JsonElement> templates)
        {
            Utf8JsonReader reader = new Utf8JsonReader(_Bytes, new JsonReaderOptions { CommentHandling = JsonCommentHandling.Allow, AllowTrailingCommas = true });
            string? name = null;
            while (reader.Read())
            {
                if (reader.CurrentDepth != 1) continue;
                if (reader.TokenType == JsonTokenType.PropertyName) name = reader.GetString();
                else if (reader.TokenType == JsonTokenType.Comment) continue;
                else if (name == "version")
                {
                    // Another value than a number stays, and the validation says so.
                    bool number = reader.TokenType == JsonTokenType.Number;
                    _VersionStart = number ? (int)reader.TokenStartIndex : -1;
                    _VersionEnd = number ? (int)reader.BytesConsumed : -1;
                }
                else if (name == "templates" && reader.TokenType == JsonTokenType.StartArray) Items(ref reader, templates);
            }
        }

        private void Items(ref Utf8JsonReader reader, List<JsonElement> templates)
        {
            Tests.Clear();
            _ListStart = (int)reader.TokenStartIndex;
            while (reader.Read() && reader.TokenType != JsonTokenType.EndArray)
            {
                if (reader.TokenType == JsonTokenType.Comment) continue;
                int start = (int)reader.TokenStartIndex;
                int depth = reader.CurrentDepth;
                bool comments = false;
                if (reader.TokenType == JsonTokenType.StartObject || reader.TokenType == JsonTokenType.StartArray)
                {
                    while (reader.Read() && reader.CurrentDepth > depth) comments |= reader.TokenType == JsonTokenType.Comment;
                }
                // An earlier list of the same name can be longer.
                if (Tests.Count < templates.Count) Tests.Add(new StoredTest(templates[Tests.Count], Dimension, Tests.Count, start, (int)reader.BytesConsumed, comments));
            }
        }
    }
}
