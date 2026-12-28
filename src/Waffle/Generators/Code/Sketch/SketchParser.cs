namespace Waffle.Generators.Code.Sketch
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text.RegularExpressions;

    /// <summary>
    /// Reads the small subset of Python that Waffle's own generated programs use: functions, assignments, conditions,
    /// loops over ranges and lists, whole numbers, text and lists. It reads only source text that ships with Waffle,
    /// never the reply of a model.
    /// </summary>
    public class SketchParser
    {
        private static readonly Regex _Token = new Regex(@"\G\s*(?:(?<n>\d+)|(?<w>[A-Za-z_]\w*)|""(?<s>[^""]*)""|(?<o>//|==|!=|<=|>=|\+=|[-+*%<>=()\[\],.:]))", RegexOptions.CultureInvariant, TimeSpan.FromSeconds(2));

        private static readonly string[][] _Levels = new string[][]
        {
            new string[] { "or" }, new string[] { "and" }, Array.Empty<string>(), new string[] { "==", "!=", "<=", ">=", "<", ">" }, new string[] { "+", "-" }, new string[] { "*", "//", "%" }
        };

        private readonly IReadOnlyList<string> _Lines;
        private List<Match> _Tokens = new List<Match>();
        private int _Position = 0;
        private int _Line = 0;

        private SketchParser(IReadOnlyList<string> lines)
        {
            _Lines = lines;
        }

        /// <summary>
        /// Parse functions.
        /// </summary>
        /// <param name="lines">Source lines, indented by four spaces per level. Not null.</param>
        /// <returns>Function nodes.</returns>
        /// <exception cref="SketchException">The source is outside the subset.</exception>
        public static List<SketchNode> Parse(IReadOnlyList<string> lines)
        {
            Guard.NoNulls(lines, nameof(lines));
            SketchParser p = new SketchParser(lines);
            List<SketchNode> ret = p.Block(0);
            if (p._Line < lines.Count || ret.Any(n => n.Kind != SketchNodeEnum.Function)) throw new SketchException("Only functions are allowed at the top level.");
            return ret;
        }

        private List<SketchNode> Block(int depth)
        {
            List<SketchNode> ret = new List<SketchNode>();
            while (_Line < _Lines.Count)
            {
                string text = _Lines[_Line];
                if (text.Trim().Length < 1)
                {
                    _Line++;
                    continue;
                }
                int indent = text.Length - text.TrimStart(' ').Length;
                if (indent < depth * 4) break;
                if (indent > depth * 4) throw Error("unexpected indentation");
                if (text.Trim() == "else:")
                {
                    if (ret.Count < 1 || ret[^1].Kind != SketchNodeEnum.If || ret[^1].Otherwise.Count > 0) throw Error("else without if");
                    _Line++;
                    ret[^1].Otherwise.AddRange(Nested(depth));
                    continue;
                }
                ret.Add(Statement(depth));
            }
            return ret;
        }

        private List<SketchNode> Nested(int depth)
        {
            List<SketchNode> body = Block(depth + 1);
            if (body.Count < 1) throw new SketchException("Line " + _Line + " needs an indented block.");
            return body;
        }

        private SketchNode Statement(int depth)
        {
            Tokenize(_Lines[_Line]);
            int line = _Line + 1;
            SketchNode node;
            bool block = true;
            if (Take("def"))
            {
                string name = Word();
                List<SketchNode> parameters = new List<SketchNode>();
                Need("(");
                while (!Take(")"))
                {
                    if (parameters.Count > 0) Need(",");
                    parameters.Add(new SketchNode(SketchNodeEnum.Name, Word(), 0, line));
                }
                node = new SketchNode(SketchNodeEnum.Function, name, 0, line, parameters.ToArray());
            }
            else if (Take("if")) node = new SketchNode(SketchNodeEnum.If, "", 0, line, Expression(0));
            else if (Take("while")) node = new SketchNode(SketchNodeEnum.While, "", 0, line, Expression(0));
            else if (Take("for"))
            {
                string name = Word();
                Need("in");
                if (Take("range"))
                {
                    Need("(");
                    List<SketchNode> bounds = Arguments(")");
                    if (bounds.Count == 1) bounds.Insert(0, new SketchNode(SketchNodeEnum.Number, "", 0, line));
                    if (bounds.Count != 2) throw Error("a range needs one or two bounds");
                    node = new SketchNode(SketchNodeEnum.ForRange, name, 0, line, bounds.ToArray());
                }
                else node = new SketchNode(SketchNodeEnum.ForEach, name, 0, line, Expression(0));
            }
            else
            {
                block = false;
                if (Take("return")) node = new SketchNode(SketchNodeEnum.Return, "", 0, line, Expression(0));
                else if (_Tokens.Count > 1 && (_Tokens[1].Value.Trim() == "=" || _Tokens[1].Value.Trim() == "+="))
                {
                    string name = Word();
                    bool add = Take("+=");
                    if (!add) Need("=");
                    node = new SketchNode(add ? SketchNodeEnum.AddAssign : SketchNodeEnum.Assign, name, 0, line, Expression(0));
                }
                else node = new SketchNode(SketchNodeEnum.Expression, "", 0, line, Expression(0));
            }
            if (block) Need(":");
            if (_Position < _Tokens.Count) throw Error("unexpected '" + _Tokens[_Position].Value.Trim() + "'");
            _Line++;
            if (block) node.Body.AddRange(Nested(depth));
            return node;
        }

        private SketchNode Expression(int level)
        {
            int line = _Line + 1;
            if (level == 2)
            {
                return Take("not") ? new SketchNode(SketchNodeEnum.Unary, "not", 0, line, Expression(2)) : Expression(3);
            }
            if (level >= _Levels.Length) return Postfix();
            SketchNode left = Expression(level + 1);
            while (true)
            {
                string? op = _Levels[level].FirstOrDefault(Take);
                if (op == null) return left;
                left = new SketchNode(SketchNodeEnum.Binary, op, 0, line, left, Expression(level + 1));
            }
        }

        private SketchNode Postfix()
        {
            int line = _Line + 1;
            if (Take("-")) return new SketchNode(SketchNodeEnum.Unary, "-", 0, line, Postfix());
            SketchNode node = Atom();
            while (true)
            {
                if (Take("["))
                {
                    node = new SketchNode(SketchNodeEnum.Index, "", 0, line, node, Expression(0));
                    Need("]");
                }
                else if (Take("."))
                {
                    string name = Word();
                    Need("(");
                    node = new SketchNode(SketchNodeEnum.Method, name, 0, line, Arguments(")").Prepend(node).ToArray());
                }
                else return node;
            }
        }

        private SketchNode Atom()
        {
            int line = _Line + 1;
            if (Take("("))
            {
                SketchNode inner = Expression(0);
                Need(")");
                return inner;
            }
            if (Take("[")) return new SketchNode(SketchNodeEnum.List, "", 0, line, Arguments("]").ToArray());
            if (_Position >= _Tokens.Count) throw Error("the line ends too early");
            Match t = _Tokens[_Position++];
            if (t.Groups["n"].Success) return new SketchNode(SketchNodeEnum.Number, "", Int64.Parse(t.Groups["n"].Value, CultureInfo.InvariantCulture), line);
            if (t.Groups["s"].Success) return new SketchNode(SketchNodeEnum.Text, t.Groups["s"].Value, 0, line);
            if (!t.Groups["w"].Success) throw Error("unexpected '" + t.Value.Trim() + "'");
            string name = t.Groups["w"].Value;
            return Take("(") ? new SketchNode(SketchNodeEnum.Call, name, 0, line, Arguments(")").ToArray()) : new SketchNode(SketchNodeEnum.Name, name, 0, line);
        }

        private List<SketchNode> Arguments(string end)
        {
            List<SketchNode> ret = new List<SketchNode>();
            while (!Take(end))
            {
                if (ret.Count > 0) Need(",");
                ret.Add(Expression(0));
            }
            return ret;
        }

        private void Tokenize(string text)
        {
            _Tokens = new List<Match>();
            _Position = 0;
            string source = text.TrimEnd();
            int at = 0;
            while (at < source.Length)
            {
                Match m = _Token.Match(source, at);
                if (!m.Success) throw Error("unknown token at column " + (at + 1));
                _Tokens.Add(m);
                at += m.Length;
            }
        }

        private bool Take(string token)
        {
            if (_Position >= _Tokens.Count || _Tokens[_Position].Groups["s"].Success || _Tokens[_Position].Value.Trim() != token) return false;
            _Position++;
            return true;
        }

        private void Need(string token)
        {
            if (!Take(token)) throw Error("expected '" + token + "'");
        }

        private string Word()
        {
            if (_Position >= _Tokens.Count || !_Tokens[_Position].Groups["w"].Success) throw Error("expected a name");
            return _Tokens[_Position++].Groups["w"].Value;
        }

        private SketchException Error(string problem)
        {
            return new SketchException("Line " + (_Line + 1) + " '" + (_Line < _Lines.Count ? _Lines[_Line].Trim() : "") + "': " + problem + ".");
        }
    }
}
