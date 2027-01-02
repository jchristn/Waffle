namespace Waffle.Generators.Code.Script
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;

    /// <summary>
    /// Splits a script into tokens, with indentation as Python has it.
    /// </summary>
    internal static class ScriptLexer
    {
        internal const int MaxLength = 20000;

        // The limit of Python. Without one, the stack of the machine would decide which programs run.
        internal const int MaxBrackets = 200;

        private static readonly string[] _Signs = new string[]
        {
            "**=", "//=", ">>=", "<<=", "**", "//", "==", "!=", "<=", ">=", "+=", "-=", "*=", "%=", "/=", "&=", "|=", "^=", "->", "<<", ">>", ":=",
            "+", "-", "*", "/", "%", "<", ">", "=", "(", ")", "[", "]", "{", "}", ",", ":", ".", ";", "&", "|", "^", "~", "@"
        };

        internal static List<ScriptToken> Read(string source)
        {
            if (source.Length > MaxLength) throw new ScriptException("the program is longer than " + MaxLength + " characters");
            string s = source.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n').Replace("\t", "    ", StringComparison.Ordinal).Replace('\u00a0', ' ') + "\n";
            List<ScriptToken> ret = new List<ScriptToken>();
            Stack<int> indents = new Stack<int>();
            indents.Push(0);
            int i = 0;
            int line = 1;
            int brackets = 0;
            bool start = true;
            while (i < s.Length)
            {
                if (start && brackets == 0)
                {
                    int from = i;
                    while (s[i] == ' ') i++;
                    if (s[i] != '\n' && s[i] != '#') Indent(ret, indents, i - from, line);
                }
                start = false;
                char c = s[i];
                if (c == '\n')
                {
                    if (brackets == 0 && ret.Count > 0 && ret[^1].Kind != ScriptTokenEnum.Line && ret[^1].Kind != ScriptTokenEnum.Dedent && ret[^1].Kind != ScriptTokenEnum.Indent) ret.Add(new ScriptToken(ScriptTokenEnum.Line, "", line));
                    line++;
                    i++;
                    start = true;
                }
                else if (c == ' ') i++;
                else if (c == '#') while (s[i] != '\n') i++;
                else if (c == '\\' && s[i + 1] == '\n')
                {
                    line++;
                    i += 2;
                }
                else if (Char.IsAsciiLetter(c) || c == '_')
                {
                    int from = i;
                    while (Char.IsAsciiLetterOrDigit(s[i]) || s[i] == '_') i++;
                    if (s[i] == '"' || s[i] == '\'') throw new ScriptException("line " + line + ": texts with a prefix such as f\"\" are not part of the language");
                    ret.Add(new ScriptToken(ScriptTokenEnum.Word, s.Substring(from, i - from), line));
                }
                else if (Char.IsAsciiDigit(c) || (c == '.' && Char.IsAsciiDigit(s[i + 1])))
                {
                    int from = i;
                    while (Char.IsAsciiLetterOrDigit(s[i]) || s[i] == '.' || s[i] == '_') i++;
                    ret.Add(new ScriptToken(ScriptTokenEnum.Number, s.Substring(from, i - from).Replace("_", "", StringComparison.Ordinal), line));
                }
                else if (c == '"' || c == '\'') i = Quoted(s, i, ret, ref line);
                else
                {
                    string sign = _Signs.FirstOrDefault(x => String.CompareOrdinal(s, i, x, 0, x.Length) == 0) ?? throw new ScriptException("line " + line + ": unexpected character " + c);
                    if ((sign == "(" || sign == "[" || sign == "{") && ++brackets > MaxBrackets) throw new ScriptException("line " + line + ": more than " + MaxBrackets + " brackets inside each other");
                    if (sign == ")" || sign == "]" || sign == "}") brackets = Math.Max(0, brackets - 1);
                    ret.Add(new ScriptToken(ScriptTokenEnum.Sign, sign, line));
                    i += sign.Length;
                }
            }
            if (brackets > 0) throw new ScriptException("a bracket is not closed");
            Indent(ret, indents, 0, line);
            ret.Add(new ScriptToken(ScriptTokenEnum.End, "", line));
            return ret;
        }

        private static void Indent(List<ScriptToken> tokens, Stack<int> indents, int width, int line)
        {
            if (width > indents.Peek())
            {
                indents.Push(width);
                tokens.Add(new ScriptToken(ScriptTokenEnum.Indent, "", line));
                return;
            }
            while (width < indents.Peek())
            {
                indents.Pop();
                tokens.Add(new ScriptToken(ScriptTokenEnum.Dedent, "", line));
            }
            if (width != indents.Peek()) throw new ScriptException("line " + line + ": the indentation fits no block");
        }

        private static int Quoted(string s, int i, List<ScriptToken> tokens, ref int line)
        {
            int first = line;
            string quote = String.CompareOrdinal(s, i, new string(s[i], 3), 0, 3) == 0 ? new string(s[i], 3) : s.Substring(i, 1);
            StringBuilder sb = new StringBuilder();
            i += quote.Length;
            while (true)
            {
                if (i >= s.Length || (s[i] == '\n' && quote.Length == 1)) throw new ScriptException("line " + first + ": a text is not closed");
                if (String.CompareOrdinal(s, i, quote, 0, quote.Length) == 0) break;
                if (s[i] == '\n') line++;
                if (s[i] != '\\')
                {
                    sb.Append(s[i++]);
                    continue;
                }
                char e = s[i + 1];
                if (e == 'n') sb.Append('\n');
                else if (e == 't') sb.Append('\t');
                else if (e == '\\' || e == '\'' || e == '"') sb.Append(e);
                else sb.Append('\\').Append(e);
                i += 2;
            }
            tokens.Add(new ScriptToken(ScriptTokenEnum.Text, sb.ToString(), first));
            return i + quote.Length;
        }
    }
}
