namespace Waffle.Generators.Code.Sketch
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

    /// <summary>
    /// Writes a sketch program as JavaScript. Thread safe (stateless).
    /// </summary>
    public static class SketchScript
    {
        private static readonly string[] _Precedence = new string[] { "||", "&&", "=== !== < > <= >=", "+ -", "* %" };

        /// <summary>
        /// Write functions as JavaScript.
        /// </summary>
        /// <param name="functions">Function nodes. Not null.</param>
        /// <returns>Listing.</returns>
        /// <exception cref="SketchException">A node has no JavaScript form here.</exception>
        public static SketchListing Write(IReadOnlyList<SketchNode> functions)
        {
            Guard.NoNulls(functions, nameof(functions));
            SketchListing ret = new SketchListing();
            foreach (SketchNode f in functions)
            {
                if (ret.Lines.Count > 0) ret.Add("", 0);
                HashSet<string> known = new HashSet<string>(f.Children.Select(p => p.Text), StringComparer.Ordinal);
                ret.Add("function " + Id(f.Text) + "(" + String.Join(", ", f.Children.Select(p => Id(p.Text))) + ") {", f.Line);
                Block(ret, f.Body, 1, known);
                ret.Add("}", 0);
            }
            return ret;
        }

        private static void Block(SketchListing listing, List<SketchNode> body, int depth, HashSet<string> known)
        {
            string pad = CodeText.Indent(CodeLanguageEnum.JavaScript, depth);
            foreach (SketchNode s in body)
            {
                switch (s.Kind)
                {
                    case SketchNodeEnum.Assign:
                        listing.Add(pad + (known.Add(s.Text) ? "let " : "") + Id(s.Text) + " = " + Expression(s.Children[0]) + ";", s.Line);
                        break;
                    case SketchNodeEnum.AddAssign:
                        listing.Add(pad + Id(s.Text) + " += " + Expression(s.Children[0]) + ";", s.Line);
                        break;
                    case SketchNodeEnum.Expression:
                        listing.Add(pad + Expression(s.Children[0]) + ";", s.Line);
                        break;
                    case SketchNodeEnum.Return:
                        listing.Add(pad + "return " + Expression(s.Children[0]) + ";", s.Line);
                        break;
                    case SketchNodeEnum.If:
                        listing.Add(pad + "if (" + Expression(s.Children[0]) + ") {", s.Line);
                        Block(listing, s.Body, depth + 1, known);
                        if (s.Otherwise.Count > 0)
                        {
                            listing.Add(pad + "} else {", 0);
                            Block(listing, s.Otherwise, depth + 1, known);
                        }
                        listing.Add(pad + "}", 0);
                        break;
                    case SketchNodeEnum.While:
                        listing.Add(pad + "while (" + Expression(s.Children[0]) + ") {", s.Line);
                        Block(listing, s.Body, depth + 1, known);
                        listing.Add(pad + "}", 0);
                        break;
                    case SketchNodeEnum.ForRange:
                        string i = Id(s.Text);
                        listing.Add(pad + "for (let " + i + " = " + Expression(s.Children[0]) + "; " + i + " < " + Expression(s.Children[1]) + "; " + i + "++) {", s.Line);
                        Block(listing, s.Body, depth + 1, known);
                        listing.Add(pad + "}", 0);
                        break;
                    case SketchNodeEnum.ForEach:
                        listing.Add(pad + "for (const " + Id(s.Text) + " of " + Expression(s.Children[0]) + ") {", s.Line);
                        Block(listing, s.Body, depth + 1, known);
                        listing.Add(pad + "}", 0);
                        break;
                    default:
                        throw new SketchException("No JavaScript form for the statement " + s.Kind + ".");
                }
            }
        }

        private static string Expression(SketchNode e)
        {
            switch (e.Kind)
            {
                case SketchNodeEnum.Number: return CodeText.I(e.Number);
                case SketchNodeEnum.Text: return "\"" + e.Text + "\"";
                case SketchNodeEnum.Name: return Id(e.Text);
                case SketchNodeEnum.List: return "[" + String.Join(", ", e.Children.Select(Expression)) + "]";
                case SketchNodeEnum.Index: return Expression(e.Children[0]) + "[" + Expression(e.Children[1]) + "]";
                case SketchNodeEnum.Unary:
                    string inner = Expression(e.Children[0]);
                    bool simple = e.Children[0].Kind != SketchNodeEnum.Binary || e.Children[0].Text == "//";
                    return (e.Text == "not" ? "!" : "-") + (simple ? inner : "(" + inner + ")");
                case SketchNodeEnum.Binary: return Binary(e);
                case SketchNodeEnum.Call: return Call(e);
                case SketchNodeEnum.Method: return Method(e);
                default: throw new SketchException("No JavaScript form for the expression " + e.Kind + ".");
            }
        }

        private static string Binary(SketchNode e)
        {
            SketchNode right = e.Children[1];
            // JavaScript compares lists by identity, so the shown code compares their text.
            if (right.Kind == SketchNodeEnum.List) return "String(" + Expression(e.Children[0]) + ") " + Operator(e.Text) + " \"" + String.Join(",", right.Children.Select(Expression)) + "\"";
            if (e.Text == "//") return "Math.floor(" + Operand(e.Children[0], 4, false) + " / " + Operand(right, 4, true) + ")";
            string op = Operator(e.Text);
            int level = Level(op);
            return Operand(e.Children[0], level, false) + " " + op + " " + Operand(right, level, true);
        }

        private static string Operand(SketchNode e, int level, bool right)
        {
            string text = Expression(e);
            if (e.Kind != SketchNodeEnum.Binary || e.Text == "//") return text;
            int own = Level(Operator(e.Text));
            return own < level || (right && own == level) ? "(" + text + ")" : text;
        }

        private static int Level(string op)
        {
            return Array.FindIndex(_Precedence, p => p.Split(' ').Contains(op));
        }

        private static string Operator(string op)
        {
            switch (op)
            {
                case "or": return "||";
                case "and": return "&&";
                case "==": return "===";
                case "!=": return "!==";
                default: return op;
            }
        }

        private static string Call(SketchNode e)
        {
            string args = String.Join(", ", e.Children.Select(Expression));
            switch (e.Text)
            {
                case "len": return args + ".length";
                case "min": return "Math.min(" + args + ")";
                case "max": return "Math.max(" + args + ")";
                case "abs": return "Math.abs(" + args + ")";
                case "int": return "Number(" + args + ")";
                case "str": return "String(" + args + ")";
                default: return Id(e.Text) + "(" + args + ")";
            }
        }

        private static string Method(SketchNode e)
        {
            string args = "(" + String.Join(", ", e.Children.Skip(1).Select(Expression)) + ")";
            string target = Expression(e.Children[0]);
            switch (e.Text)
            {
                case "append": return target + ".push" + args;
                case "split": return target + ".split" + args;
                case "strip": return target + ".trim" + args;
                case "rjust": return target + ".padStart" + args;
                default: throw new SketchException("No JavaScript form for the method " + e.Text + ".");
            }
        }

        private static string Id(string name)
        {
            return CodeText.Identifier(CodeLanguageEnum.JavaScript, name);
        }
    }
}
