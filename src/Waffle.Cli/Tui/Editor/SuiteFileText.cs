namespace Waffle.Cli.Tui.Editor
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text;

    /// <summary>
    /// The text of a suite file with the positions of its templates and its version, so one template can be replaced,
    /// added or removed while every other byte of the file (comments, formatting, the other templates) stays as it was.
    /// Comments (<c>//</c> and <c>/* */</c>) and trailing commas are allowed, as the suite loader allows them.
    /// </summary>
    public class SuiteFileText
    {
        private const string _WrapStart = "{\"templates\":[";
        private const string _WrapEnd = "\n]}";

        private readonly string _Content;

        /// <summary>
        /// The file text.
        /// </summary>
        public string Content
        {
            get { return _Content; }
        }

        /// <summary>
        /// The templates, in file order.
        /// </summary>
        public List<TemplateSpan> Templates { get; } = new List<TemplateSpan>();

        /// <summary>
        /// True when the root object has a templates array.
        /// </summary>
        public bool HasTemplatesArray
        {
            get { return ArrayOpen >= 0 && ArrayClose > ArrayOpen; }
        }

        /// <summary>
        /// Offset of the templates array's opening bracket, or -1.
        /// </summary>
        public int ArrayOpen { get; private set; } = -1;

        /// <summary>
        /// Offset of the templates array's closing bracket, or -1.
        /// </summary>
        public int ArrayClose { get; private set; } = -1;

        /// <summary>
        /// Offset of the suite version number, or -1.
        /// </summary>
        public int VersionStart { get; private set; } = -1;

        /// <summary>
        /// Offset just after the suite version number, or -1.
        /// </summary>
        public int VersionEnd { get; private set; } = -1;

        /// <summary>
        /// The suite version, or null when it is missing or not a whole number.
        /// </summary>
        public int? Version
        {
            get
            {
                if (VersionStart < 0) return null;
                int value;
                if (Int32.TryParse(_Content.Substring(VersionStart, VersionEnd - VersionStart), NumberStyles.Integer, CultureInfo.InvariantCulture, out value)) return value;
                return null;
            }
        }

        private SuiteFileText(string content)
        {
            _Content = content;
        }

        /// <summary>
        /// Scan a suite file. A file that is not a JSON object, or has no templates array, scans without templates.
        /// </summary>
        /// <param name="content">File text. Not null.</param>
        /// <returns>The scanned file.</returns>
        /// <exception cref="ArgumentNullException">Content is null.</exception>
        public static SuiteFileText Parse(string content)
        {
            ArgumentNullException.ThrowIfNull(content);
            SuiteFileText file = new SuiteFileText(content);
            file.Scan();
            return file;
        }

        /// <summary>
        /// Find a template by id.
        /// </summary>
        /// <param name="id">Template id.</param>
        /// <returns>The span, or null.</returns>
        public TemplateSpan? Find(string? id)
        {
            if (String.IsNullOrEmpty(id)) return null;
            return Templates.FirstOrDefault(t => String.Equals(t.Id, id, StringComparison.Ordinal));
        }

        /// <summary>
        /// A template's text, with the indentation it has in the file removed.
        /// </summary>
        /// <param name="span">Template. Not null.</param>
        /// <returns>Text starting with the opening brace.</returns>
        /// <exception cref="ArgumentNullException">Span is null.</exception>
        public string TemplateText(TemplateSpan span)
        {
            ArgumentNullException.ThrowIfNull(span);
            return Dedent(_Content.Substring(span.Start, span.End - span.Start), span.Indent);
        }

        /// <summary>
        /// The file with one template replaced.
        /// </summary>
        /// <param name="span">Template to replace. Not null.</param>
        /// <param name="templateText">New template text, without file indentation.</param>
        /// <returns>New file text.</returns>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        public string Replace(TemplateSpan span, string templateText)
        {
            ArgumentNullException.ThrowIfNull(span);
            ArgumentNullException.ThrowIfNull(templateText);
            return _Content.Substring(0, span.Start) + Indent(templateText.TrimEnd(), span.Indent) + _Content.Substring(span.End);
        }

        /// <summary>
        /// The file with a template added at the end of the templates array.
        /// </summary>
        /// <param name="templateText">Template text, without file indentation. Not null.</param>
        /// <returns>New file text.</returns>
        /// <exception cref="ArgumentNullException">Template text is null.</exception>
        /// <exception cref="InvalidOperationException">The file has no templates array.</exception>
        public string Append(string templateText)
        {
            ArgumentNullException.ThrowIfNull(templateText);
            if (!HasTemplatesArray) throw new InvalidOperationException("The suite file has no templates array.");
            string text = templateText.TrimEnd();
            if (Templates.Count > 0)
            {
                TemplateSpan last = Templates[Templates.Count - 1];
                int next = SkipTrivia(last.End);
                if (next < _Content.Length && _Content[next] == ',')
                    return _Content.Substring(0, next + 1) + "\n" + last.Indent + Indent(text, last.Indent) + _Content.Substring(next + 1);
                return _Content.Substring(0, last.End) + ",\n" + last.Indent + Indent(text, last.Indent) + _Content.Substring(last.End);
            }
            string outer = LineIndent(ArrayOpen);
            string inner = outer + "  ";
            string between = _Content.Substring(ArrayOpen + 1, ArrayClose - ArrayOpen - 1);
            if (between.Trim().Length == 0)
                return _Content.Substring(0, ArrayOpen + 1) + "\n" + inner + Indent(text, inner) + "\n" + outer + _Content.Substring(ArrayClose);
            return _Content.Substring(0, ArrayClose) + "\n" + inner + Indent(text, inner) + "\n" + outer + _Content.Substring(ArrayClose);
        }

        /// <summary>
        /// The file with one template removed, with the comma that separated it.
        /// </summary>
        /// <param name="span">Template. Not null.</param>
        /// <returns>New file text.</returns>
        /// <exception cref="ArgumentNullException">Span is null.</exception>
        public string Remove(TemplateSpan span)
        {
            ArgumentNullException.ThrowIfNull(span);
            int lineStart = LineStart(span.Start);
            int start = _Content.Substring(lineStart, span.Start - lineStart).Trim().Length == 0 ? lineStart : span.Start;
            int next = SkipTrivia(span.End);
            if (next < _Content.Length && _Content[next] == ',')
            {
                int end = next + 1;
                int eol = _Content.IndexOf('\n', end);
                if (eol >= 0 && _Content.Substring(end, eol - end).Trim().Length == 0) end = eol + 1;
                return _Content.Substring(0, start) + _Content.Substring(end);
            }
            int prev = span.Start - 1;
            while (prev >= 0 && Char.IsWhiteSpace(_Content[prev])) prev--;
            if (prev >= 0 && _Content[prev] == ',') return _Content.Substring(0, prev) + _Content.Substring(span.End);
            return _Content.Substring(0, start) + _Content.Substring(span.End).TrimStart(' ', '\t');
        }

        /// <summary>
        /// The file with the suite version set.
        /// </summary>
        /// <param name="version">Version. Values below 1 count as 1.</param>
        /// <returns>New file text, or the same text when the file has no numeric version.</returns>
        public string WithVersion(int version)
        {
            if (VersionStart < 0) return _Content;
            return _Content.Substring(0, VersionStart) + Math.Max(1, version).ToString(CultureInfo.InvariantCulture) + _Content.Substring(VersionEnd);
        }

        /// <summary>
        /// The id of a template's text (one JSON object), or null when it has no string id or does not scan.
        /// </summary>
        /// <param name="templateText">Template text. Not null.</param>
        /// <returns>Id, or null.</returns>
        public static string? IdOf(string templateText)
        {
            ArgumentNullException.ThrowIfNull(templateText);
            SuiteFileText wrapped = Parse(_WrapStart + templateText + _WrapEnd);
            if (wrapped.Templates.Count != 1 || wrapped.Templates[0].IdStart < 0) return null;
            return wrapped.Templates[0].Id;
        }

        /// <summary>
        /// A template's text with its id changed, leaving the rest of the text as it is.
        /// </summary>
        /// <param name="templateText">Template text (one JSON object). Not null.</param>
        /// <param name="id">New id. Not null.</param>
        /// <returns>Text, unchanged when the template has no string id.</returns>
        public static string WithId(string templateText, string id)
        {
            ArgumentNullException.ThrowIfNull(templateText);
            ArgumentNullException.ThrowIfNull(id);
            SuiteFileText wrapped = Parse(_WrapStart + templateText + _WrapEnd);
            if (wrapped.Templates.Count != 1 || wrapped.Templates[0].IdStart < 0) return templateText;
            int start = wrapped.Templates[0].IdStart - _WrapStart.Length;
            int end = wrapped.Templates[0].IdEnd - _WrapStart.Length;
            return templateText.Substring(0, start) + "\"" + System.Text.Json.JsonEncodedText.Encode(id).ToString() + "\"" + templateText.Substring(end);
        }

        /// <summary>
        /// Remove an indentation prefix from every line after the first.
        /// </summary>
        /// <param name="text">Text.</param>
        /// <param name="indent">Prefix.</param>
        /// <returns>Text.</returns>
        public static string Dedent(string? text, string? indent)
        {
            if (String.IsNullOrEmpty(text) || String.IsNullOrEmpty(indent)) return text ?? "";
            string[] lines = text.Replace("\r\n", "\n").Split('\n');
            for (int i = 1; i < lines.Length; i++)
                if (lines[i].StartsWith(indent, StringComparison.Ordinal)) lines[i] = lines[i].Substring(indent.Length);
            return String.Join("\n", lines);
        }

        /// <summary>
        /// Add an indentation prefix to every non-empty line after the first.
        /// </summary>
        /// <param name="text">Text.</param>
        /// <param name="indent">Prefix.</param>
        /// <returns>Text.</returns>
        public static string Indent(string? text, string? indent)
        {
            if (String.IsNullOrEmpty(text) || String.IsNullOrEmpty(indent)) return text ?? "";
            string[] lines = text.Replace("\r\n", "\n").Split('\n');
            for (int i = 1; i < lines.Length; i++)
                if (lines[i].Length > 0) lines[i] = indent + lines[i];
            return String.Join("\n", lines);
        }

        private int LineStart(int offset)
        {
            int nl = offset > 0 ? _Content.LastIndexOf('\n', offset - 1) : -1;
            return nl + 1;
        }

        private string LineIndent(int offset)
        {
            int start = LineStart(offset);
            StringBuilder sb = new StringBuilder();
            for (int i = start; i < offset && (_Content[i] == ' ' || _Content[i] == '\t'); i++) sb.Append(_Content[i]);
            return sb.ToString();
        }

        private int SkipTrivia(int i)
        {
            while (i < _Content.Length)
            {
                char c = _Content[i];
                if (Char.IsWhiteSpace(c))
                {
                    i++;
                }
                else if (c == '/' && i + 1 < _Content.Length && _Content[i + 1] == '/')
                {
                    int nl = _Content.IndexOf('\n', i);
                    i = nl < 0 ? _Content.Length : nl + 1;
                }
                else if (c == '/' && i + 1 < _Content.Length && _Content[i + 1] == '*')
                {
                    int close = _Content.IndexOf("*/", i + 2, StringComparison.Ordinal);
                    i = close < 0 ? _Content.Length : close + 2;
                }
                else
                {
                    break;
                }
            }
            return i;
        }

        private int ScanString(int i)
        {
            // i is at the opening quote; returns the offset after the closing quote.
            i++;
            while (i < _Content.Length)
            {
                char c = _Content[i];
                if (c == '\\') i += 2;
                else if (c == '"') return i + 1;
                else i++;
            }
            return _Content.Length;
        }

        private static string Unquote(string token)
        {
            if (token.Length < 2) return "";
            string inner = token.Substring(1, token.Length - 2);
            if (inner.IndexOf('\\') < 0) return inner;
            try
            {
                using (System.Text.Json.JsonDocument doc = System.Text.Json.JsonDocument.Parse(token))
                {
                    return doc.RootElement.GetString() ?? "";
                }
            }
            catch (System.Text.Json.JsonException)
            {
                return inner;
            }
        }

        private void Scan()
        {
            List<char> stack = new List<char>();
            string pendingKey = "";
            int pendingKeyDepth = -1;
            TemplateSpan? current = null;
            int i = SkipTrivia(0);
            if (i >= _Content.Length || _Content[i] != '{') return;
            while (i < _Content.Length)
            {
                i = SkipTrivia(i);
                if (i >= _Content.Length) break;
                char c = _Content[i];
                int depth = stack.Count;
                if (c == '{' || c == '[')
                {
                    if (c == '[' && depth == 1 && pendingKeyDepth == 1 && pendingKey == "templates" && ArrayOpen < 0)
                    {
                        ArrayOpen = i;
                    }
                    else if (c == '{' && depth == 2 && ArrayOpen >= 0 && ArrayClose < 0 && stack[1] == '[')
                    {
                        current = new TemplateSpan { Index = Templates.Count, Start = i, Indent = LineIndent(i) };
                    }
                    stack.Add(c);
                    pendingKey = "";
                    pendingKeyDepth = -1;
                    i++;
                }
                else if (c == '}' || c == ']')
                {
                    if (stack.Count == 0) return;
                    stack.RemoveAt(stack.Count - 1);
                    if (c == '}' && stack.Count == 2 && current != null)
                    {
                        current.End = i + 1;
                        Templates.Add(current);
                        current = null;
                    }
                    else if (c == ']' && stack.Count == 1 && ArrayOpen >= 0 && ArrayClose < 0)
                    {
                        ArrayClose = i;
                    }
                    i++;
                    if (stack.Count == 0) return;
                }
                else if (c == '"')
                {
                    int end = ScanString(i);
                    string token = _Content.Substring(i, end - i);
                    int after = SkipTrivia(end);
                    if (after < _Content.Length && _Content[after] == ':')
                    {
                        pendingKey = Unquote(token);
                        pendingKeyDepth = depth;
                        i = after + 1;
                        continue;
                    }
                    if (pendingKeyDepth == 3 && pendingKey == "id" && current != null && depth == 3 && current.IdStart < 0)
                    {
                        current.Id = Unquote(token);
                        current.IdStart = i;
                        current.IdEnd = end;
                    }
                    pendingKey = "";
                    pendingKeyDepth = -1;
                    i = end;
                }
                else if (c == ',' || c == ':')
                {
                    i++;
                }
                else
                {
                    int start = i;
                    while (i < _Content.Length && "{}[],:\"/".IndexOf(_Content[i]) < 0 && !Char.IsWhiteSpace(_Content[i])) i++;
                    if (i == start) i++;
                    if (depth == 1 && pendingKeyDepth == 1 && pendingKey == "version" && VersionStart < 0)
                    {
                        VersionStart = start;
                        VersionEnd = i;
                    }
                    pendingKey = "";
                    pendingKeyDepth = -1;
                }
            }
        }
    }
}
