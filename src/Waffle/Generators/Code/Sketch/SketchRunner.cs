namespace Waffle.Generators.Code.Sketch
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;

    /// <summary>
    /// Computes what a sketch program returns. It refuses everything that Python and JavaScript would not do alike:
    /// negative or missing indexes, a negative operand of %, division by zero, numbers above 2^53, mixed types. Not
    /// thread safe.
    /// </summary>
    public class SketchRunner
    {
        /// <summary>
        /// Most statements and expressions one run may evaluate.
        /// </summary>
        public const int MaxWork = 200000;

        private const long _MaxNumber = 1L << 53;

        private readonly Dictionary<string, SketchNode> _Functions;
        private int _Work = 0;
        private int _Depth = 0;

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="functions">Function nodes. Not null.</param>
        public SketchRunner(IReadOnlyList<SketchNode> functions)
        {
            Guard.NoNulls(functions, nameof(functions));
            _Functions = functions.ToDictionary(f => f.Text, StringComparer.Ordinal);
        }

        /// <summary>
        /// Run a function.
        /// </summary>
        /// <param name="name">Function name. Not null.</param>
        /// <param name="arguments">Arguments. Not null.</param>
        /// <returns>Value, or null when the function returns nothing.</returns>
        /// <exception cref="SketchException">The run fails.</exception>
        public object? Run(string name, IReadOnlyList<object> arguments)
        {
            ArgumentNullException.ThrowIfNull(name);
            Guard.NoNulls(arguments, nameof(arguments));
            SketchNode? f;
            if (!_Functions.TryGetValue(name, out f)) throw new SketchException("No function " + name + ".");
            if (f.Children.Count != arguments.Count) throw new SketchException(name + " takes " + f.Children.Count + " arguments.");
            if (++_Depth > 20) throw new SketchException("Calls are nested too deeply.");
            Dictionary<string, object> scope = new Dictionary<string, object>(StringComparer.Ordinal);
            for (int i = 0; i < arguments.Count; i++) scope[f.Children[i].Text] = arguments[i];
            object? result;
            Block(f.Body, scope, out result);
            _Depth--;
            return result;
        }

        private bool Block(List<SketchNode> body, Dictionary<string, object> scope, out object? result)
        {
            result = null;
            foreach (SketchNode s in body)
            {
                Count();
                switch (s.Kind)
                {
                    case SketchNodeEnum.Assign:
                        scope[s.Text] = Value(s.Children[0], scope);
                        break;
                    case SketchNodeEnum.AddAssign:
                        scope[s.Text] = Operate("+", Get(s.Text, scope), Value(s.Children[0], scope));
                        break;
                    case SketchNodeEnum.Expression:
                        Evaluate(s.Children[0], scope);
                        break;
                    case SketchNodeEnum.Return:
                        result = Value(s.Children[0], scope);
                        return true;
                    case SketchNodeEnum.If:
                        if (Block(Truth(s.Children[0], scope) ? s.Body : s.Otherwise, scope, out result)) return true;
                        break;
                    case SketchNodeEnum.While:
                        while (Truth(s.Children[0], scope))
                        {
                            Count();
                            if (Block(s.Body, scope, out result)) return true;
                        }
                        break;
                    case SketchNodeEnum.ForRange:
                        long end = Number(s.Children[1], scope);
                        for (long i = Number(s.Children[0], scope); i < end; i++)
                        {
                            Count();
                            scope[s.Text] = i;
                            if (Block(s.Body, scope, out result)) return true;
                        }
                        break;
                    case SketchNodeEnum.ForEach:
                        foreach (object item in Items(Value(s.Children[0], scope)).ToList())
                        {
                            Count();
                            scope[s.Text] = item;
                            if (Block(s.Body, scope, out result)) return true;
                        }
                        break;
                    default:
                        throw new SketchException("Cannot run the statement " + s.Kind + ".");
                }
            }
            return false;
        }

        private object Value(SketchNode e, Dictionary<string, object> scope)
        {
            return Evaluate(e, scope) ?? throw new SketchException("Line " + e.Line + " uses a value that is not there.");
        }

        private object? Evaluate(SketchNode e, Dictionary<string, object> scope)
        {
            Count();
            switch (e.Kind)
            {
                case SketchNodeEnum.Number: return e.Number;
                case SketchNodeEnum.Text: return e.Text;
                case SketchNodeEnum.Name: return Get(e.Text, scope);
                case SketchNodeEnum.List: return e.Children.Select(c => Value(c, scope)).ToList();
                case SketchNodeEnum.Index:
                    List<object> list = Items(Value(e.Children[0], scope));
                    long at = Number(e.Children[1], scope);
                    if (at < 0 || at >= list.Count) throw new SketchException("Line " + e.Line + " reads index " + at + " of " + list.Count + " items.");
                    return list[(int)at];
                case SketchNodeEnum.Unary:
                    if (e.Text == "not") return !Truth(e.Children[0], scope);
                    return -Number(e.Children[0], scope);
                case SketchNodeEnum.Binary:
                    if (e.Text == "and") return Truth(e.Children[0], scope) && Truth(e.Children[1], scope);
                    if (e.Text == "or") return Truth(e.Children[0], scope) || Truth(e.Children[1], scope);
                    return Operate(e.Text, Value(e.Children[0], scope), Value(e.Children[1], scope));
                case SketchNodeEnum.Call: return Call(e, e.Children.Select(c => Value(c, scope)).ToList());
                case SketchNodeEnum.Method: return Method(e, e.Children.Select(c => Value(c, scope)).ToList());
                default: throw new SketchException("Cannot evaluate " + e.Kind + ".");
            }
        }

        private object? Call(SketchNode e, List<object> args)
        {
            if (_Functions.ContainsKey(e.Text)) return Run(e.Text, args);
            switch (e.Text + "/" + args.Count)
            {
                case "len/1": return (long)Items(args[0]).Count;
                case "min/2": return Math.Min(Whole(args[0]), Whole(args[1]));
                case "max/2": return Math.Max(Whole(args[0]), Whole(args[1]));
                case "abs/1": return Math.Abs(Whole(args[0]));
                case "str/1": return Whole(args[0]).ToString(CultureInfo.InvariantCulture);
                case "int/1":
                    string text = args[0] as string ?? throw new SketchException("int takes a text.");
                    long n;
                    if (text.Length < 1 || !text.All(Char.IsAsciiDigit) || !Int64.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out n)) throw new SketchException("'" + text + "' is not a whole number.");
                    return Checked(n);
                default: throw new SketchException("No function " + e.Text + " with " + args.Count + " arguments.");
            }
        }

        private static object? Method(SketchNode e, List<object> args)
        {
            string? text = args[0] as string;
            switch (e.Text + "/" + (args.Count - 1))
            {
                case "append/1":
                    Items(args[0]).Add(args[1]);
                    return null;
                case "split/1" when text != null && args[1] is string separator && separator.Length > 0:
                    return text.Split(separator).Select(p => (object)p).ToList();
                case "strip/0" when text != null:
                    return text.Trim(' ');
                case "rjust/2" when text != null && args[2] is string pad && pad.Length == 1:
                    return text.PadLeft((int)Math.Clamp(Whole(args[1]), 0, 100), pad[0]);
                default:
                    throw new SketchException("No method " + e.Text + " for these values.");
            }
        }

        private static object Operate(string op, object a, object b)
        {
            if (op == "==") return Same(a, b);
            if (op == "!=") return !Same(a, b);
            if (op == "+" && a is string s && b is string t) return s + t;
            long x = Whole(a);
            long y = Whole(b);
            switch (op)
            {
                case "+": return Checked(x + y);
                case "-": return Checked(x - y);
                case "*":
                    if (Math.Abs((double)x * y) > _MaxNumber) throw new SketchException("The number is too large.");
                    return x * y;
                case "//":
                    if (y == 0) throw new SketchException("Division by zero.");
                    return CodeText.FloorDiv(x, y);
                case "%":
                    if (x < 0 || y <= 0) throw new SketchException("Python and JavaScript differ for % of negative numbers.");
                    return x % y;
                case "<": return x < y;
                case ">": return x > y;
                case "<=": return x <= y;
                case ">=": return x >= y;
                default: throw new SketchException("Unknown operator " + op + ".");
            }
        }

        private static bool Same(object a, object b)
        {
            if (a is List<object> x && b is List<object> y) return x.Count == y.Count && x.Zip(y, Same).All(v => v);
            if (a.GetType() != b.GetType()) throw new SketchException("Cannot compare different types.");
            return a.Equals(b);
        }

        private static object Get(string name, Dictionary<string, object> scope)
        {
            object? value;
            return scope.TryGetValue(name, out value) ? value : throw new SketchException("The variable " + name + " has no value.");
        }

        private bool Truth(SketchNode e, Dictionary<string, object> scope)
        {
            return Value(e, scope) as bool? ?? throw new SketchException("Line " + e.Line + " needs a condition.");
        }

        private long Number(SketchNode e, Dictionary<string, object> scope)
        {
            return Whole(Value(e, scope));
        }

        private static List<object> Items(object value)
        {
            return value as List<object> ?? throw new SketchException("A list is needed here.");
        }

        private static long Whole(object value)
        {
            return value is long n ? n : throw new SketchException("A whole number is needed here.");
        }

        private static long Checked(long value)
        {
            if (value > _MaxNumber || value < -_MaxNumber) throw new SketchException("The number is too large.");
            return value;
        }

        private void Count()
        {
            if (++_Work > MaxWork) throw new SketchException("The program does not end.");
        }
    }
}
