namespace Waffle.Generators.Code.Script
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Runtime.CompilerServices;

    /// <summary>
    /// Reads a script: the part of Python that works on numbers, texts, lists, tuples, dicts and sets, with functions,
    /// loops, conditions and comprehensions. Anything else is an error that names it. Not thread safe.
    /// </summary>
    internal sealed class ScriptParser
    {
        private static readonly string[] _Refused = new string[] { "import", "from", "class", "try", "except", "finally", "raise", "with", "yield", "async", "await", "assert", "match" };
        private static readonly string[] _Reserved = new string[] { "and", "or", "not", "in", "is", "if", "else", "elif", "for", "while", "return", "def", "lambda", "break", "continue", "pass", "del", "nonlocal", "global" };
        private static readonly string[][] _Levels = new string[][] { new string[] { "|" }, new string[] { "^" }, new string[] { "&" }, new string[] { "<<", ">>" }, new string[] { "+", "-" }, new string[] { "*", "/", "//", "%" } };

        private readonly List<ScriptToken> _Tokens;
        private int _At = 0;

        private ScriptParser(List<ScriptToken> tokens)
        {
            _Tokens = tokens;
        }

        internal static List<ScriptNode> Parse(string source)
        {
            ArgumentNullException.ThrowIfNull(source);
            return ScriptHost.Roomy(() => Read(source));
        }

        private static List<ScriptNode> Read(string source)
        {
            ScriptParser p = new ScriptParser(ScriptLexer.Read(source));
            List<ScriptNode> ret = new List<ScriptNode>();
            try
            {
                while (p.Next.Kind != ScriptTokenEnum.End) p.Statement(ret);
            }
            catch (InsufficientExecutionStackException e)
            {
                throw new ScriptException("the program is nested too deeply", e);
            }
            return ret;
        }

        private ScriptToken Next
        {
            get { return _Tokens[_At]; }
        }

        private bool Is(string text)
        {
            return (Next.Kind == ScriptTokenEnum.Sign || Next.Kind == ScriptTokenEnum.Word) && Next.Text == text;
        }

        private bool Take(string text)
        {
            if (!Is(text)) return false;
            _At++;
            return true;
        }

        private void Need(string text)
        {
            if (!Take(text)) throw Error("expected " + text);
        }

        private ScriptException Error(string message)
        {
            return new ScriptException("line " + Next.Line + ": " + message + (Next.Text.Length > 0 ? " at " + Next.Text : ""));
        }

        private ScriptNode Node(ScriptNodeEnum kind, string text, params ScriptNode[] children)
        {
            return new ScriptNode(kind, text, null, Next.Line, children);
        }

        private string Name()
        {
            if (Next.Kind != ScriptTokenEnum.Word || _Reserved.Contains(Next.Text) || _Refused.Contains(Next.Text)) throw Error("expected a name");
            return _Tokens[_At++].Text;
        }

        private void Block(List<ScriptNode> body)
        {
            RuntimeHelpers.EnsureSufficientExecutionStack();
            Need(":");
            if (Next.Kind != ScriptTokenEnum.Line)
            {
                Simple(body);
                return;
            }
            _At++;
            if (Next.Kind != ScriptTokenEnum.Indent) throw Error("expected an indented block");
            _At++;
            while (Next.Kind != ScriptTokenEnum.Dedent) Statement(body);
            _At++;
        }

        private void Statement(List<ScriptNode> into)
        {
            if (Next.Kind == ScriptTokenEnum.Indent) throw Error("unexpected indentation");
            // Names of types say nothing about the run.
            if (Is("from") && _Tokens[_At + 1].Text == "typing")
            {
                while (Next.Kind != ScriptTokenEnum.Line) _At++;
                _At++;
                return;
            }
            if (Next.Kind == ScriptTokenEnum.Word && _Refused.Contains(Next.Text) && (Next.Text != "match" || _Tokens[_At + 1].Kind == ScriptTokenEnum.Word)) throw Error("'" + Next.Text + "' is not part of the language");
            ScriptNode node;
            if (Take("def"))
            {
                node = Node(ScriptNodeEnum.Function, Name());
                Need("(");
                Parameters(node, ")");
                Need(")");
                if (Take("->")) Test();
                Block(node.Body);
            }
            else if (Take("if")) node = If();
            else if (Take("while"))
            {
                node = Node(ScriptNodeEnum.While, "", Test());
                Block(node.Body);
                if (Take("else")) Block(node.Otherwise);
            }
            else if (Take("for"))
            {
                ScriptNode target = Targets();
                Need("in");
                node = Node(ScriptNodeEnum.For, "", target, Tests());
                Block(node.Body);
                if (Take("else")) Block(node.Otherwise);
            }
            else
            {
                Simple(into);
                return;
            }
            into.Add(node);
        }

        private ScriptNode If()
        {
            RuntimeHelpers.EnsureSufficientExecutionStack();
            ScriptNode node = Node(ScriptNodeEnum.If, "", Test());
            Block(node.Body);
            if (Take("elif")) node.Otherwise.Add(If());
            else if (Take("else")) Block(node.Otherwise);
            return node;
        }

        // Statements on one line, separated by semicolons.
        private void Simple(List<ScriptNode> into)
        {
            do
            {
                if (Next.Kind == ScriptTokenEnum.Line) break;
                into.Add(Small());
            }
            while (Take(";"));
            if (Next.Kind != ScriptTokenEnum.Line) throw Error("unexpected text");
            _At++;
        }

        private ScriptNode Small()
        {
            if (Take("return")) return Next.Kind == ScriptTokenEnum.Line || Is(";") ? Node(ScriptNodeEnum.Return, "", Node(ScriptNodeEnum.Constant, "None")) : Node(ScriptNodeEnum.Return, "", Tests());
            if (Take("break")) return Node(ScriptNodeEnum.Break, "");
            if (Take("continue")) return Node(ScriptNodeEnum.Continue, "");
            if (Take("pass")) return Node(ScriptNodeEnum.Pass, "");
            if (Take("nonlocal") || Take("global"))
            {
                List<string> names = new List<string> { Name() };
                while (Take(",")) names.Add(Name());
                return Node(ScriptNodeEnum.Outer, String.Join(",", names));
            }
            if (Take("del"))
            {
                ScriptNode deleted = Node(ScriptNodeEnum.Delete, "", Primary());
                if (deleted.Children[0].Kind == ScriptNodeEnum.Name) return Node(ScriptNodeEnum.Pass, "");
                return deleted.Children[0].Kind == ScriptNodeEnum.Index ? deleted : throw Error("only items can be deleted");
            }
            ScriptNode first = Tests();
            if (Take(":"))
            {
                // A type after a name says nothing about the run.
                Test();
                if (!Is("=")) return Node(ScriptNodeEnum.Pass, "");
            }
            if (Next.Kind == ScriptTokenEnum.Sign && Next.Text.Length > 1 && Next.Text[^1] == '=' && Next.Text != "==" && Next.Text != "!=" && Next.Text != "<=" && Next.Text != ">=" && Next.Text != ":=")
            {
                string sign = _Tokens[_At++].Text;
                Target(first, false);
                return Node(ScriptNodeEnum.Change, sign.Substring(0, sign.Length - 1), first, Tests());
            }
            if (!Is("=")) return Node(ScriptNodeEnum.Expression, "", first);
            ScriptNode assign = Node(ScriptNodeEnum.Assign, "", first);
            while (Take("="))
            {
                Target(assign.Children[^1], true);
                assign.Children.Add(Tests());
            }
            return assign;
        }

        private void Target(ScriptNode node, bool several)
        {
            RuntimeHelpers.EnsureSufficientExecutionStack();
            if (node.Kind == ScriptNodeEnum.Name || node.Kind == ScriptNodeEnum.Index) return;
            if (!several || (node.Kind != ScriptNodeEnum.Tuple && node.Kind != ScriptNodeEnum.List)) throw Error("cannot assign to this");
            if (node.Children.Count(c => c.Kind == ScriptNodeEnum.Star) > 1) throw Error("two targets have a star");
            foreach (ScriptNode child in node.Children) Target(child.Kind == ScriptNodeEnum.Star ? child.Children[0] : child, true);
        }

        // The names after "for".
        private ScriptNode Targets()
        {
            RuntimeHelpers.EnsureSufficientExecutionStack();
            List<ScriptNode> names = new List<ScriptNode>();
            bool comma = false;
            do
            {
                if (Is("in")) break;
                if (Take("("))
                {
                    names.Add(Targets());
                    Need(")");
                }
                else if (Take("*")) names.Add(Node(ScriptNodeEnum.Star, "", Node(ScriptNodeEnum.Name, Name())));
                else names.Add(Node(ScriptNodeEnum.Name, Name()));
                comma = Is(",") || comma;
            }
            while (Take(","));
            return names.Count == 1 && !comma ? names[0] : Node(ScriptNodeEnum.Tuple, "", names.ToArray());
        }

        private void Parameters(ScriptNode function, string end)
        {
            while (!Is(end))
            {
                ScriptNode p = Node(ScriptNodeEnum.Parameter, Name());
                if (end == ")" && Take(":")) Test();
                if (Take("=")) p.Children.Add(Test());
                else if (function.Children.Count > 0 && function.Children[^1].Children.Count > 0) throw Error("a parameter without a default follows one with a default");
                function.Children.Add(p);
                if (!Take(",")) break;
            }
        }

        // One value, or a tuple without parentheses.
        private ScriptNode Tests()
        {
            ScriptNode first = Item();
            if (!Is(",")) return first.Kind != ScriptNodeEnum.Star ? first : throw Error("a star needs a list or tuple");
            ScriptNode tuple = Node(ScriptNodeEnum.Tuple, "", first);
            while (Take(","))
            {
                if (Next.Kind == ScriptTokenEnum.Line || Is("=") || Is(")") || Is("]") || Is(":") || Is(";")) break;
                tuple.Children.Add(Item());
            }
            return tuple;
        }

        // A value of a list, tuple, set or call, maybe with a star.
        private ScriptNode Item()
        {
            return Take("*") ? Node(ScriptNodeEnum.Star, "", Or()) : Test();
        }

        private ScriptNode Test()
        {
            RuntimeHelpers.EnsureSufficientExecutionStack();
            if (Take("lambda"))
            {
                ScriptNode l = Node(ScriptNodeEnum.Lambda, "lambda");
                Parameters(l, ":");
                Need(":");
                l.Body.Add(Test());
                return l;
            }
            ScriptNode value = Or();
            if (value.Kind == ScriptNodeEnum.Name && Take(":=")) return Node(ScriptNodeEnum.Named, "", value, Test());
            if (!Take("if")) return value;
            ScriptNode condition = Or();
            Need("else");
            return Node(ScriptNodeEnum.Choice, "", value, condition, Test());
        }

        private ScriptNode Or()
        {
            ScriptNode first = And();
            if (!Is("or")) return first;
            ScriptNode ret = Node(ScriptNodeEnum.Or, "", first);
            while (Take("or")) ret.Children.Add(And());
            return ret;
        }

        private ScriptNode And()
        {
            ScriptNode first = Not();
            if (!Is("and")) return first;
            ScriptNode ret = Node(ScriptNodeEnum.And, "", first);
            while (Take("and")) ret.Children.Add(Not());
            return ret;
        }

        private ScriptNode Not()
        {
            RuntimeHelpers.EnsureSufficientExecutionStack();
            return Take("not") ? Node(ScriptNodeEnum.Unary, "not", Not()) : Compare();
        }

        private ScriptNode Compare()
        {
            ScriptNode first = Binary(0);
            List<string> signs = new List<string>();
            List<ScriptNode> values = new List<ScriptNode> { first };
            while (true)
            {
                string? sign = null;
                if (Is("<") || Is(">") || Is("==") || Is("!=") || Is("<=") || Is(">=") || Is("in")) sign = _Tokens[_At++].Text;
                else if (Take("is")) sign = Take("not") ? "is not" : "is";
                else if (Is("not") && _Tokens[_At + 1].Text == "in")
                {
                    _At += 2;
                    sign = "not in";
                }
                if (sign == null) break;
                signs.Add(sign);
                values.Add(Binary(0));
            }
            return signs.Count < 1 ? first : Node(ScriptNodeEnum.Compare, String.Join(",", signs), values.ToArray());
        }

        private ScriptNode Binary(int level)
        {
            if (level == _Levels.Length) return Unary();
            ScriptNode left = Binary(level + 1);
            while (Next.Kind == ScriptTokenEnum.Sign && _Levels[level].Contains(Next.Text))
            {
                string sign = _Tokens[_At++].Text;
                left = Node(ScriptNodeEnum.Binary, sign, left, Binary(level + 1));
            }
            return left;
        }

        private ScriptNode Unary()
        {
            RuntimeHelpers.EnsureSufficientExecutionStack();
            if (Is("-") || Is("+") || Is("~")) return Node(ScriptNodeEnum.Unary, _Tokens[_At++].Text, Unary());
            ScriptNode value = Primary();
            return Take("**") ? Node(ScriptNodeEnum.Binary, "**", value, Unary()) : value;
        }

        private ScriptNode Primary()
        {
            ScriptNode ret = Atom();
            while (true)
            {
                if (Take("."))
                {
                    if (Next.Text.StartsWith("__", StringComparison.Ordinal)) throw Error("such a name is not part of the language");
                    ret = Node(ScriptNodeEnum.Attribute, Name(), ret);
                }
                else if (Take("["))
                {
                    ret = Node(ScriptNodeEnum.Index, "", ret, Subscript());
                    Need("]");
                }
                else if (Take("("))
                {
                    ret = Node(ScriptNodeEnum.Call, "", ret);
                    while (!Is(")"))
                    {
                        if (Is("**")) throw Error("arguments with two stars are not part of the language");
                        if (Next.Kind == ScriptTokenEnum.Word && _Tokens[_At + 1].Kind == ScriptTokenEnum.Sign && _Tokens[_At + 1].Text == "=")
                        {
                            string name = Name();
                            _At++;
                            ret.Children.Add(Node(ScriptNodeEnum.Keyword, name, Test()));
                        }
                        else
                        {
                            ScriptNode value = Item();
                            ret.Children.Add(Is("for") ? Comprehension("generator", value) : value);
                        }
                        if (!Take(",")) break;
                    }
                    Need(")");
                }
                else return ret;
            }
        }

        private ScriptNode Subscript()
        {
            ScriptNode none = Node(ScriptNodeEnum.Constant, "None");
            ScriptNode start = Is(":") ? none : Tests();
            if (!Take(":")) return start;
            ScriptNode end = Is(":") || Is("]") ? none : Test();
            ScriptNode step = Take(":") && !Is("]") ? Test() : none;
            return Node(ScriptNodeEnum.Slice, "", start, end, step);
        }

        private ScriptNode Comprehension(string kind, params ScriptNode[] element)
        {
            ScriptNode ret = Node(ScriptNodeEnum.Comprehension, kind, element);
            while (Take("for"))
            {
                ScriptNode target = Targets();
                Need("in");
                ScriptNode loop = Node(ScriptNodeEnum.For, "", target, Or());
                while (Take("if")) loop.Children.Add(Or());
                ret.Body.Add(loop);
            }
            return ret;
        }

        private ScriptNode Atom()
        {
            ScriptToken t = Next;
            if (t.Kind == ScriptTokenEnum.Number)
            {
                _At++;
                long whole;
                double real;
                if (Int64.TryParse(t.Text, NumberStyles.None, CultureInfo.InvariantCulture, out whole)) return new ScriptNode(ScriptNodeEnum.Number, t.Text, whole, t.Line);
                if (t.Text.Any(c => c == '.' || c == 'e' || c == 'E') && Double.TryParse(t.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out real)) return new ScriptNode(ScriptNodeEnum.Number, t.Text, real, t.Line);
                throw new ScriptException("line " + t.Line + ": the number " + t.Text + " is not supported");
            }
            if (t.Kind == ScriptTokenEnum.Text)
            {
                string text = "";
                while (Next.Kind == ScriptTokenEnum.Text) text += _Tokens[_At++].Text;
                return new ScriptNode(ScriptNodeEnum.Text, "", text, t.Line);
            }
            if (Take("True")) return new ScriptNode(ScriptNodeEnum.Constant, "True", true, t.Line);
            if (Take("False")) return new ScriptNode(ScriptNodeEnum.Constant, "False", false, t.Line);
            if (Take("None")) return new ScriptNode(ScriptNodeEnum.Constant, "None", null, t.Line);
            if (Take("(")) return Parentheses();
            if (Take("["))
            {
                ScriptNode list = Node(ScriptNodeEnum.List, "");
                while (!Is("]"))
                {
                    list.Children.Add(Item());
                    if (list.Children.Count == 1 && Is("for")) list = Comprehension("list", list.Children[0]);
                    if (!Take(",")) break;
                }
                Need("]");
                return list;
            }
            if (Take("{")) return Braces();
            if (t.Kind == ScriptTokenEnum.Word) return Node(ScriptNodeEnum.Name, Name());
            throw Error("unexpected text");
        }

        private ScriptNode Parentheses()
        {
            RuntimeHelpers.EnsureSufficientExecutionStack();
            if (Take(")")) return Node(ScriptNodeEnum.Tuple, "");
            ScriptNode value = Tests();
            if (Is("for")) value = Comprehension("generator", value);
            Need(")");
            return value;
        }

        private ScriptNode Braces()
        {
            if (Take("}")) return Node(ScriptNodeEnum.Dict, "");
            ScriptNode first = Item();
            ScriptNode ret;
            if (Take(":"))
            {
                ScriptNode value = Test();
                if (Is("for")) ret = Comprehension("dict", first, value);
                else
                {
                    ret = Node(ScriptNodeEnum.Dict, "", first, value);
                    while (Take(",") && !Is("}"))
                    {
                        ret.Children.Add(Test());
                        Need(":");
                        ret.Children.Add(Test());
                    }
                }
            }
            else if (Is("for")) ret = Comprehension("set", first);
            else
            {
                ret = Node(ScriptNodeEnum.Set, "", first);
                while (Take(",") && !Is("}")) ret.Children.Add(Item());
            }
            Need("}");
            return ret;
        }
    }
}
