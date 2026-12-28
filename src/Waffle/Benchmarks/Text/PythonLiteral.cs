namespace Waffle.Benchmarks.Text
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Numerics;
    using System.Text;

    /// <summary>
    /// Reads a Python literal and writes it in one canonical form, so that two literals are equal in Python exactly when their forms are the same. Nothing is run.
    /// </summary>
    internal sealed class PythonLiteral
    {
        private const int _MaxDepth = 100;
        private readonly string _Text;
        private int _At = 0;
        private int _Depth = 0;

        private PythonLiteral(string text)
        {
            _Text = text;
        }

        // Null when the text is not one literal. Expressions and calls are not, except set(), list(), dict() and tuple().
        internal static string? Parse(string text)
        {
            ArgumentNullException.ThrowIfNull(text);
            PythonLiteral reader = new PythonLiteral(text.Trim());
            try
            {
                string value = reader.Value();
                reader.Skip();
                return reader._At == reader._Text.Length ? value : null;
            }
            catch (FormatException)
            {
                return null;
            }
        }

        private string Value()
        {
            Skip();
            if (++_Depth > _MaxDepth) throw new FormatException();
            char c = Peek();
            string ret;
            if (c == '[') ret = "[" + String.Join(",", Items(']', out _)) + "]";
            else if (c == '(') ret = Parentheses();
            else if (c == '{') ret = Braces();
            else if (c == '-' || c == '+' || c == '.' || Char.IsAsciiDigit(c)) ret = Number();
            else ret = Word();
            _Depth--;
            return ret;
        }

        private List<string> Items(char end, out bool comma)
        {
            _At++;
            comma = false;
            List<string> ret = new List<string>();
            while (true)
            {
                Skip();
                if (Peek() == end) break;
                if (ret.Count > 0 && !comma) throw new FormatException();
                ret.Add(Value());
                Skip();
                comma = Peek() == ',';
                if (comma) _At++;
            }
            _At++;
            return ret;
        }

        private string Parentheses()
        {
            bool comma;
            List<string> items = Items(')', out comma);
            return items.Count == 1 && !comma ? items[0] : "(" + String.Join(",", items) + ")";
        }

        private string Braces()
        {
            _At++;
            SortedDictionary<string, string> pairs = new SortedDictionary<string, string>(StringComparer.Ordinal);
            bool? dictionary = null;
            bool comma = true;
            while (true)
            {
                Skip();
                if (Peek() == '}') break;
                if (!comma) throw new FormatException();
                string key = Value();
                // Lists, dictionaries and sets cannot be keys.
                if (key[0] == '[' || key[0] == '{') throw new FormatException();
                Skip();
                bool pair = Peek() == ':';
                if (dictionary != null && dictionary != pair) throw new FormatException();
                dictionary = pair;
                if (pair) _At++;
                pairs[key] = pair ? Value() : "";
                Skip();
                comma = Peek() == ',';
                if (comma) _At++;
            }
            _At++;
            return dictionary == false ? "{set " + String.Join(",", pairs.Keys) + "}" : "{" + String.Join(",", pairs.Select(p => p.Key + ":" + p.Value)) + "}";
        }

        private string Number()
        {
            bool negative = false;
            while (Peek() == '-' || Peek() == '+')
            {
                negative ^= _Text[_At++] == '-';
                Skip();
            }
            int start = _At;
            while (_At < _Text.Length && (Char.IsAsciiLetterOrDigit(_Text[_At]) || _Text[_At] == '.' || _Text[_At] == '_' || ((_Text[_At] == '-' || _Text[_At] == '+') && (_Text[_At - 1] == 'e' || _Text[_At - 1] == 'E')))) _At++;
            string text = _Text.Substring(start, _At - start);
            if (text == "True" || text == "False") return text == "False" ? "0" : negative ? "-1" : "1";
            if (text.Length < 1 || text.StartsWith('_') || text.EndsWith('_') || text.Contains("__", StringComparison.Ordinal)) throw new FormatException();
            text = text.Replace("_", "", StringComparison.Ordinal);
            BigInteger whole;
            if (BigInteger.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out whole))
            {
                if (text.Length > 1 && text[0] == '0' && !whole.IsZero) throw new FormatException();
                return (negative ? -whole : whole).ToString(CultureInfo.InvariantCulture);
            }
            double real;
            if (!Double.TryParse(text, NumberStyles.AllowDecimalPoint | NumberStyles.AllowExponent, CultureInfo.InvariantCulture, out real)) throw new FormatException();
            if (negative) real = -real;
            // 1.0 equals 1 in Python.
            return Double.IsInteger(real) ? new BigInteger(real).ToString(CultureInfo.InvariantCulture) : real.ToString("R", CultureInfo.InvariantCulture);
        }

        private string Word()
        {
            int start = _At;
            while (_At < _Text.Length && Char.IsAsciiLetter(_Text[_At])) _At++;
            string word = _Text.Substring(start, _At - start);
            if (Peek() == '\'' || Peek() == '"') return Strings(start);
            switch (word)
            {
                case "None": return "None";
                case "True": return "1";
                case "False": return "0";
                case "set":
                case "list":
                case "dict":
                case "tuple":
                    Skip();
                    if (Peek() != '(') throw new FormatException();
                    _At++;
                    Skip();
                    if (Peek() != ')') throw new FormatException();
                    _At++;
                    return word == "set" ? "{set }" : word == "list" ? "[]" : word == "dict" ? "{}" : "()";
                default: throw new FormatException();
            }
        }

        // Strings that follow each other are one string.
        private string Strings(int start)
        {
            StringBuilder sb = new StringBuilder();
            bool? bytes = null;
            _At = start;
            while (true)
            {
                int quote = _At;
                while (_At < _Text.Length && Char.IsAsciiLetter(_Text[_At])) _At++;
                string prefix = _Text.Substring(quote, _At - quote).ToLowerInvariant();
                if (prefix.Length > 0 && prefix != "r" && prefix != "u" && prefix != "b" && prefix != "br" && prefix != "rb") throw new FormatException();
                bool isBytes = prefix.Contains('b', StringComparison.Ordinal);
                if (bytes != null && bytes != isBytes) throw new FormatException();
                bytes = isBytes;
                One(sb, prefix.Contains('r', StringComparison.Ordinal), isBytes);
                int after = _At;
                Skip();
                int look = _At;
                while (look < _Text.Length && look < _At + 2 && Char.IsAsciiLetter(_Text[look])) look++;
                if (look < _Text.Length && (_Text[look] == '\'' || _Text[look] == '"')) continue;
                _At = after;
                break;
            }
            // Every sign that has a meaning in the form is escaped.
            return (bytes == true ? "b\"" : "\"") + String.Concat(sb.ToString().Select(c => Char.IsAsciiLetterOrDigit(c) ? c.ToString() : "\\" + ((int)c).ToString("x4", CultureInfo.InvariantCulture))) + "\"";
        }

        private void One(StringBuilder sb, bool raw, bool bytes)
        {
            char quote = Peek();
            if (quote != '\'' && quote != '"') throw new FormatException();
            bool triple = String.CompareOrdinal(_Text, _At, new string(quote, 3), 0, 3) == 0;
            _At += triple ? 3 : 1;
            while (true)
            {
                char c = Peek();
                if (c == quote && (!triple || String.CompareOrdinal(_Text, _At, new string(quote, 3), 0, 3) == 0)) break;
                if ((c == '\n' && !triple) || (bytes && c > '\x7f')) throw new FormatException();
                _At++;
                if (c != '\\') sb.Append(c);
                else if (raw) sb.Append(c).Append(Next());
                else Escape(sb, bytes);
            }
            _At += triple ? 3 : 1;
        }

        private void Escape(StringBuilder sb, bool bytes)
        {
            char c = Next();
            const string names = "abfnrtv\\'\"";
            const string values = "\a\b\f\n\r\t\v\\'\"";
            int known = names.IndexOf(c, StringComparison.Ordinal);
            if (known >= 0) sb.Append(values[known]);
            else if (c == '\n') return;
            else if (c >= '0' && c <= '7')
            {
                int value = c - '0';
                for (int i = 0; i < 2 && _At < _Text.Length && _Text[_At] >= '0' && _Text[_At] <= '7'; i++) value = (value * 8) + (_Text[_At++] - '0');
                sb.Append((char)value);
            }
            else if (c == 'x') sb.Append((char)Hex(2));
            else if (c == 'u' && !bytes) sb.Append((char)Hex(4));
            else if (c == 'U' && !bytes)
            {
                int value = Hex(8);
                if (!Rune.IsValid(value)) throw new FormatException();
                sb.Append(new Rune(value).ToString());
            }
            else if (c == 'N' && !bytes) throw new FormatException();
            else sb.Append('\\').Append(c);
        }

        private int Hex(int digits)
        {
            int value;
            if (_At + digits > _Text.Length || !Int32.TryParse(_Text.AsSpan(_At, digits), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out value)) throw new FormatException();
            _At += digits;
            return value;
        }

        private char Next()
        {
            char ret = Peek();
            if (ret == '\0' && _At >= _Text.Length) throw new FormatException();
            _At++;
            return ret;
        }

        private char Peek()
        {
            if (_At < _Text.Length) return _Text[_At];
            return _Depth > 0 && _At > _Text.Length ? throw new FormatException() : '\0';
        }

        // Spaces, line breaks inside of brackets, and comments. Outside of brackets only empty lines and comments may follow the value.
        private void Skip()
        {
            while (_At < _Text.Length)
            {
                if (_Text[_At] == '#')
                {
                    while (_At < _Text.Length && _Text[_At] != '\n') _At++;
                }
                else if (_Text[_At] == ' ' || _Text[_At] == '\t' || _Text[_At] == '\r' || _Text[_At] == '\n') _At++;
                else return;
            }
        }
    }
}
