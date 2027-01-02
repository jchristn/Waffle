namespace Waffle.Generators.Output.Data
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text;
    using System.Text.RegularExpressions;

    /// <summary>
    /// Reads and writes the part of YAML that the prompts allow: mappings and lists in block style, and values on one
    /// line that are plain or in single or double quotes. Everything else is reported, never guessed. A plain value that
    /// YAML 1.1 and 1.2 read differently (no, 012, 12:30, a date) is marked as doubtful.
    /// </summary>
    internal sealed class StrictYaml
    {
        private static readonly TimeSpan _Timeout = TimeSpan.FromSeconds(5);
        private static readonly Regex _Number = new Regex(@"^-?(?:0|[1-9]\d*)(?:\.\d+)?\z", RegexOptions.CultureInvariant, _Timeout);
        private static readonly Regex _Word = new Regex(@"^(?:y|n|yes|no|on|off)\z", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase, _Timeout);
        // Other ways to write numbers, times and dates that one version or the other knows.
        private static readonly Regex _Doubtful = new Regex(@"^(?:[-+]?(?:\d[\d_]*)?\.?[\d_]*(?:[eE][-+]?\d+)?|[-+]?0x[\da-fA-F_]+|0o[0-7]+|[-+]?0b[01_]+|[-+]?\d[\d_]*(?::[0-5]?\d)+(?:\.\d*)?|\d{4}-\d\d?-\d\d?(?:[Tt ].*)?|[-+]?\.(?:inf|Inf|INF)|\.(?:nan|NaN|NAN)|=|<<)\z", RegexOptions.CultureInvariant, _Timeout);

        private readonly List<string> _Lines = new List<string>();
        private readonly List<int> _Numbers = new List<int>();
        private int _At = 0;

        private StrictYaml(string text)
        {
            string[] all = text.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
            for (int i = 0; i < all.Length; i++)
            {
                string content = all[i].TrimStart(' ', '\t');
                if (content.Length < 1 || content[0] == '#') continue;
                if (_Lines.Count < 1 && all[i].TrimEnd() == "---") continue;
                if (all[i].TrimEnd() == "...") break;
                if (all[i].StartsWith("---", StringComparison.Ordinal)) throw Bad("more than one document", i + 1);
                if (all[i].Substring(0, all[i].Length - content.Length).Contains('\t', StringComparison.Ordinal)) throw Bad("a tab in the indentation", i + 1);
                _Lines.Add(all[i].TrimEnd(' ', '\t'));
                _Numbers.Add(i + 1);
            }
        }

        /// <summary>
        /// Read a document.
        /// </summary>
        /// <exception cref="FormatException">The text is not in the part of YAML that this class reads.</exception>
        internal static DataNode Read(string text)
        {
            ArgumentNullException.ThrowIfNull(text);
            StrictYaml y = new StrictYaml(text);
            if (y._Lines.Count < 1) throw new FormatException("the document is empty");
            DataNode ret = y.Node(Indent(y._Lines[0]), 0);
            if (y._At < y._Lines.Count) throw y.Bad("the indentation does not fit the lines above");
            return ret;
        }

        internal static string Write(DataNode node)
        {
            ArgumentNullException.ThrowIfNull(node);
            StringBuilder sb = new StringBuilder();
            Write(sb, node, 0, false);
            return sb.ToString().TrimEnd('\n');
        }

        // Plain when every reader takes it for the same text, in double quotes otherwise.
        internal static string Scalar(string value)
        {
            ArgumentNullException.ThrowIfNull(value);
            bool plain = value.Length > 0 && value.Trim() == value && !value.Any(c => c < ' ') && "!&*-?:,[]{}#|>@`\"'%".IndexOf(value[0], StringComparison.Ordinal) < 0
                && !value.Contains(": ", StringComparison.Ordinal) && !value.Contains(" #", StringComparison.Ordinal) && !value.EndsWith(':');
            if (plain)
            {
                DataNode read = Plain(value);
                plain = read.Kind == DataKindEnum.Text && read.Doubt == null;
            }
            return plain ? value : DataNode.Quote(value);
        }

        private static void Write(StringBuilder sb, DataNode node, int indent, bool started)
        {
            if (node.Kind == DataKindEnum.List)
                foreach (DataNode i in node.Items)
                {
                    sb.Append(' ', started ? 0 : indent).Append('-');
                    started = false;
                    Value(sb, i, indent + 2, true);
                }
            else
                foreach (KeyValuePair<string, DataNode> m in node.Members)
                {
                    sb.Append(' ', started ? 0 : indent).Append(Scalar(m.Key)).Append(':');
                    started = false;
                    Value(sb, m.Value, indent + 2, false);
                }
        }

        private static void Value(StringBuilder sb, DataNode v, int indent, bool inList)
        {
            bool list = v.Kind == DataKindEnum.List;
            if ((list ? v.Items.Count : v.Members.Count) > 0)
            {
                sb.Append(inList ? " " : "\n");
                Write(sb, v, indent, inList);
            }
            else sb.Append(' ').Append(list ? "[]" : v.Kind == DataKindEnum.Object ? "{}" : v.Kind == DataKindEnum.Text ? Scalar(v.Value) : v.Value).Append('\n');
        }

        private DataNode Node(int indent, int depth)
        {
            if (depth > 30) throw Bad("nested too deeply");
            string line = _Lines[_At].Substring(indent);
            if (line == "-" || line.StartsWith("- ", StringComparison.Ordinal)) return ReadList(indent, depth);
            if (KeyEnd(line) >= 0) return ReadObject(indent, depth);
            DataNode ret = Value(line);
            _At++;
            NoMore(indent);
            return ret;
        }

        private DataNode ReadList(int indent, int depth)
        {
            DataNode ret = DataNode.List(Array.Empty<DataNode>());
            while (_At < _Lines.Count && Indent(_Lines[_At]) == indent)
            {
                string line = _Lines[_At].Substring(indent);
                if (line != "-" && !line.StartsWith("- ", StringComparison.Ordinal)) break;
                string rest = line.Substring(1).TrimStart(' ');
                if (rest.Length < 1 || rest[0] == '#')
                {
                    _At++;
                    ret.Items.Add(_At < _Lines.Count && Indent(_Lines[_At]) > indent ? Node(Indent(_Lines[_At]), depth + 1) : DataNode.Nothing());
                }
                else
                {
                    // What follows the dash starts a value of its own at its column.
                    int column = indent + line.Length - rest.Length;
                    _Lines[_At] = new string(' ', column) + rest;
                    ret.Items.Add(Node(column, depth + 1));
                }
                NoMore(indent);
            }
            return ret;
        }

        private DataNode ReadObject(int indent, int depth)
        {
            DataNode ret = DataNode.Object();
            while (_At < _Lines.Count && Indent(_Lines[_At]) == indent)
            {
                string line = _Lines[_At].Substring(indent);
                if (line == "-" || line.StartsWith("- ", StringComparison.Ordinal)) break;
                int end = KeyEnd(line);
                if (end < 0) throw Bad("a line that is not \"key: value\"");
                DataNode key = Value(line.Substring(0, end).TrimEnd());
                string name = key.Value;
                if (ret.Get(name) != null) throw Bad("the key \"" + name + "\" stands twice");
                if (key.Kind != DataKindEnum.Text || key.Doubt != null) ret.DoubtfulKeys.Add(name);
                string rest = line.Substring(end + 1).TrimStart(' ', '\t');
                if (rest.Length > 0 && rest[0] != '#')
                {
                    ret.With(name, Value(rest));
                    _At++;
                }
                else
                {
                    _At++;
                    int next = _At < _Lines.Count ? Indent(_Lines[_At]) : -1;
                    // A list may stand at the column of its key.
                    bool list = next == indent && (_Lines[_At].Substring(next) == "-" || _Lines[_At].Substring(next).StartsWith("- ", StringComparison.Ordinal));
                    ret.With(name, next > indent || list ? Node(next, depth + 1) : DataNode.Nothing());
                }
                NoMore(indent);
            }
            return ret;
        }

        // Nothing that is indented deeper may follow a value that is complete.
        private void NoMore(int indent)
        {
            if (_At < _Lines.Count && Indent(_Lines[_At]) > indent) throw Bad("a value on more than one line, or an indentation that does not fit the lines above");
        }

        // Where the colon after the key stands, or -1.
        private int KeyEnd(string line)
        {
            int from = 0;
            if (line[0] == '"' || line[0] == '\'')
            {
                from = Close(line);
                if (from < 0) return -1;
                from++;
                while (from < line.Length && line[from] == ' ') from++;
                return from < line.Length && line[from] == ':' && (from + 1 == line.Length || line[from + 1] == ' ') ? from : -1;
            }
            if (line.StartsWith("? ", StringComparison.Ordinal)) throw Bad("a key that starts with a question mark");
            for (int i = from; i < line.Length; i++)
            {
                if (line[i] == '#' && i > 0 && line[i - 1] == ' ') return -1;
                if (line[i] == ':' && (i + 1 == line.Length || line[i + 1] == ' ' || line[i + 1] == '\t')) return i;
            }
            return -1;
        }

        private static int Close(string s)
        {
            for (int i = 1; i < s.Length; i++)
            {
                if (s[0] == '"' && s[i] == '\\') i++;
                else if (s[i] == s[0])
                {
                    if (s[0] == '\'' && i + 1 < s.Length && s[i + 1] == '\'') i++;
                    else return i;
                }
            }
            return -1;
        }

        private DataNode Value(string s)
        {
            if (s.Length < 1) throw Bad("an empty key");
            char c = s[0];
            if (c == '"' || c == '\'')
            {
                int end = Close(s);
                if (end < 0) throw Bad("a quote that is not closed on its line");
                string after = s.Substring(end + 1);
                if (after.Trim().Length > 0 && !after.TrimStart().StartsWith('#') || after.StartsWith('#')) throw Bad("text after a closing quote");
                string inside = s.Substring(1, end - 1);
                return DataNode.Text(c == '"' ? Unescape(inside) : inside.Replace("''", "'", StringComparison.Ordinal));
            }
            int comment = s.IndexOf(" #", StringComparison.Ordinal);
            if (comment >= 0) s = s.Substring(0, comment).TrimEnd();
            if (s == "[]") return DataNode.List(Array.Empty<DataNode>());
            if (s == "{}") return DataNode.Object();
            if (c == '[' || c == '{') throw Bad("a list or an object in brackets");
            if (c == '|' || c == '>') throw Bad("a block of text with | or >");
            if (c == '&' || c == '*' || c == '!') throw Bad("an anchor, an alias or a tag, or text that starts with " + c + " without quotes");
            if (c == '@' || c == '`' || c == '%' || c == ',' || c == ']' || c == '}') throw Bad("text that starts with " + c + " without quotes");
            if ((c == '-' || c == '?' || c == ':') && (s.Length < 2 || s[1] == ' ')) throw Bad("text that starts with \"" + c + " \" without quotes");
            if (s.Contains(": ", StringComparison.Ordinal) || s.EndsWith(':')) throw Bad("text with a colon and a space without quotes");
            return Plain(s);
        }

        private static DataNode Plain(string s)
        {
            switch (s)
            {
                case "~":
                case "null":
                case "Null":
                case "NULL":
                    return DataNode.Nothing();
                case "true":
                case "True":
                case "TRUE":
                    return DataNode.Bool(true);
                case "false":
                case "False":
                case "FALSE":
                    return DataNode.Bool(false);
            }
            if (_Number.IsMatch(s)) return DataNode.Digits(s);
            DataNode ret = DataNode.Text(s);
            if (_Word.IsMatch(s)) ret.Doubt = "some readers take it for true or false";
            else if (_Doubtful.IsMatch(s) && (s.Any(Char.IsAsciiDigit) || s.StartsWith('.') && s.Length > 1 || s == "=" || s == "<<" || s[^1] is 'f' or 'F' or 'n' or 'N')) ret.Doubt = "some readers take it for a number, a date or a time";
            return ret;
        }

        private string Unescape(string s)
        {
            if (!s.Contains('\\', StringComparison.Ordinal)) return s;
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < s.Length; i++)
            {
                if (s[i] != '\\')
                {
                    sb.Append(s[i]);
                    continue;
                }
                char c = ++i < s.Length ? s[i] : ' ';
                int known = "0abtnvfre\"/\\ N_LP\t".IndexOf(c, StringComparison.Ordinal);
                if (known >= 0)
                {
                    sb.Append("\0\a\b\t\n\v\f\r\u001b\"/\\ \u0085\u00a0\u2028\u2029\t"[known]);
                    continue;
                }
                int digits = c == 'x' ? 2 : c == 'u' ? 4 : c == 'U' ? 8 : 0;
                if (digits < 1 || i + digits > s.Length - 1 || !Int32.TryParse(s.AsSpan(i + 1, digits), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out int code) || code > 0x10FFFF || code < 0) throw Bad("the escape \\" + c + " that YAML does not know");
                if (code > 0xFFFF) sb.Append(Char.ConvertFromUtf32(code));
                else sb.Append((char)code);
                i += digits;
            }
            return sb.ToString();
        }

        private static int Indent(string line)
        {
            int n = 0;
            while (n < line.Length && line[n] == ' ') n++;
            return n;
        }

        private FormatException Bad(string what)
        {
            return Bad(what, _Numbers[Math.Min(_At, _Numbers.Count - 1)]);
        }

        private static FormatException Bad(string what, int line)
        {
            return new FormatException("line " + line.ToString(CultureInfo.InvariantCulture) + ": " + what);
        }
    }
}
