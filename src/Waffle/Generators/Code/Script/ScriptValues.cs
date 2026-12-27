namespace Waffle.Generators.Code.Script
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Runtime.CompilerServices;
    using System.Text;

    /// <summary>
    /// The values of a script and what Python says about them: long, double, bool, string, null for None, List for a list,
    /// object array for a tuple, ScriptDict for dicts and sets, ScriptRange and ScriptFunction.
    /// </summary>
    internal static class ScriptValues
    {
        internal const long MaxNumber = 1L << 61;

        internal static string Type(object? v)
        {
            switch (v)
            {
                case null: return "None";
                case bool: return "bool";
                case long: return "int";
                case double: return "float";
                case string: return "str";
                case List<object?>: return "list";
                case object?[]: return "tuple";
                case ScriptDict d: return d.IsSet ? "set" : "dict";
                case ScriptRange: return "range";
                default: return "function";
            }
        }

        internal static bool True(object? v)
        {
            switch (v)
            {
                case null: return false;
                case bool b: return b;
                case long n: return n != 0;
                case double d: return d != 0;
                case string s: return s.Length > 0;
                case List<object?> l: return l.Count > 0;
                case object?[] t: return t.Length > 0;
                case ScriptDict d: return d.Count > 0;
                case ScriptRange r: return r.Count > 0;
                default: return true;
            }
        }

        // A bool counts as the number 0 or 1.
        internal static bool Whole(object? v, out long number)
        {
            number = v is long n ? n : v is bool b && b ? 1 : 0;
            return v is long || v is bool;
        }

        internal static long Whole(object? v, string what)
        {
            long n;
            if (!Whole(v, out n)) throw new ScriptException(what + " must be a whole number, not " + Type(v));
            return n;
        }

        internal static bool Real(object? v, out double number)
        {
            long n;
            number = v is double d ? d : Whole(v, out n) ? n : 0;
            return v is double || v is long || v is bool;
        }

        // The items of a list or tuple; null for anything else.
        internal static IReadOnlyList<object?>? Sequence(object? v)
        {
            return v is List<object?> l ? l : v as object?[];
        }

        internal static bool Same(object? a, object? b)
        {
            RuntimeHelpers.EnsureSufficientExecutionStack();
            long m;
            long n;
            double x;
            double y;
            if (Whole(a, out m) && Whole(b, out n)) return m == n;
            if (Real(a, out x) && Real(b, out y)) return x == y;
            if (a is string s && b is string t) return String.Equals(s, t, StringComparison.Ordinal);
            if ((a is List<object?> && b is List<object?>) || (a is object?[] && b is object?[])) return Equal(Sequence(a)!, Sequence(b)!, Same);
            if (a is ScriptDict c && b is ScriptDict d)
            {
                if (c.IsSet != d.IsSet || c.Count != d.Count) return false;
                object? other;
                return c.Items().All(i => d.Find(i.Key, out other) && (c.IsSet || Same(i.Value, other)));
            }
            if (a is ScriptRange p && b is ScriptRange q) return p.Count == q.Count && (p.Count == 0 || (p.Start == q.Start && (p.Count == 1 || p.Step == q.Step)));
            return ReferenceEquals(a, b);
        }

        // Whether a result is the expected one; a tuple is as good as a list with the same items.
        internal static bool Matches(object? expected, object? actual)
        {
            RuntimeHelpers.EnsureSufficientExecutionStack();
            IReadOnlyList<object?>? a = Sequence(expected);
            IReadOnlyList<object?>? b = Sequence(actual);
            return a != null && b != null ? Equal(a, b, Matches) : Same(expected, actual);
        }

        private static bool Equal(IReadOnlyList<object?> a, IReadOnlyList<object?> b, Func<object?, object?, bool> same)
        {
            if (a.Count != b.Count) return false;
            for (int i = 0; i < a.Count; i++)
                if (!same(a[i], b[i])) return false;
            return true;
        }

        internal static int Compare(object? a, object? b)
        {
            RuntimeHelpers.EnsureSufficientExecutionStack();
            long m;
            long n;
            double x;
            double y;
            if (Whole(a, out m) && Whole(b, out n)) return m.CompareTo(n);
            if (Real(a, out x) && Real(b, out y)) return x < y ? -1 : x > y ? 1 : 0;
            if (a is string s && b is string t) return String.CompareOrdinal(s, t);
            if ((a is List<object?> && b is List<object?>) || (a is object?[] && b is object?[]))
            {
                IReadOnlyList<object?> p = Sequence(a)!;
                IReadOnlyList<object?> q = Sequence(b)!;
                for (int i = 0; i < p.Count && i < q.Count; i++)
                    if (!Same(p[i], q[i])) return Compare(p[i], q[i]);
                return p.Count.CompareTo(q.Count);
            }
            throw new ScriptException("cannot order " + Type(a) + " and " + Type(b));
        }

        // A text that is equal for equal keys, so that 1, 1.0 and True are one key as in Python.
        internal static string Key(object? v)
        {
            if (v is string text) return "s" + text;
            StringBuilder sb = new StringBuilder();
            Key(sb, v);
            return sb.ToString();
        }

        private static void Key(StringBuilder sb, object? v)
        {
            RuntimeHelpers.EnsureSufficientExecutionStack();
            if (sb.Length > ScriptInterpreter.MaxText) throw new ScriptException("a key is too long");
            long n;
            if (v == null) sb.Append('-');
            else if (Whole(v, out n)) sb.Append('n').Append(n.ToString(CultureInfo.InvariantCulture));
            else if (v is double d) sb.Append(Math.Floor(d) == d && Math.Abs(d) < MaxNumber ? "n" + ((long)d).ToString(CultureInfo.InvariantCulture) : "d" + d.ToString("R", CultureInfo.InvariantCulture));
            // The length keeps texts inside a tuple apart.
            else if (v is string s) sb.Append('t').Append(s.Length).Append(':').Append(s);
            else if (v is object?[] t)
            {
                sb.Append('(');
                foreach (object? item in t) Key(sb, item);
                sb.Append(')');
            }
            else throw new ScriptException("a " + Type(v) + " cannot be a key or a member of a set");
        }

        // The text that str or repr give.
        internal static string Text(object? v, bool quoted)
        {
            StringBuilder sb = new StringBuilder();
            Write(sb, v, quoted);
            return sb.ToString();
        }

        private static void Write(StringBuilder sb, object? v, bool quoted)
        {
            RuntimeHelpers.EnsureSufficientExecutionStack();
            if (sb.Length > ScriptInterpreter.MaxText) throw new ScriptException("a text is too long");
            switch (v)
            {
                case null: sb.Append("None"); break;
                case bool b: sb.Append(b ? "True" : "False"); break;
                case long n: sb.Append(n.ToString(CultureInfo.InvariantCulture)); break;
                case double d: sb.Append(Double.IsPositiveInfinity(d) ? "inf" : Double.IsNegativeInfinity(d) ? "-inf" : Math.Floor(d) == d && Math.Abs(d) < 1e16 ? d.ToString("0.0", CultureInfo.InvariantCulture) : d.ToString("R", CultureInfo.InvariantCulture)); break;
                case string s: sb.Append(quoted ? Quoted(s) : s); break;
                case List<object?> l: Items(sb, "[", l, "]"); break;
                case object?[] t: Items(sb, "(", t, t.Length == 1 ? ",)" : ")"); break;
                case ScriptDict d when d.IsSet:
                    if (d.Count < 1) sb.Append("set()");
                    else Items(sb, "{", d.Items().Select(i => i.Key).ToList(), "}");
                    break;
                case ScriptDict d:
                    string between = "{";
                    foreach (KeyValuePair<object?, object?> i in d.Items())
                    {
                        sb.Append(between);
                        Write(sb, i.Key, true);
                        sb.Append(": ");
                        Write(sb, i.Value, true);
                        between = ", ";
                    }
                    sb.Append(d.Count < 1 ? "{}" : "}");
                    break;
                default: sb.Append('<').Append(Type(v)).Append('>'); break;
            }
        }

        // In single quotes, or in double ones when the text has only single ones inside.
        private static string Quoted(string s)
        {
            string quote = s.Contains('\'') && !s.Contains('"') ? "\"" : "'";
            return quote + s.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("\n", "\\n", StringComparison.Ordinal).Replace("\t", "\\t", StringComparison.Ordinal).Replace(quote == "'" ? "'" : "\0", quote == "'" ? "\\'" : "\0", StringComparison.Ordinal) + quote;
        }

        private static void Items(StringBuilder sb, string start, IReadOnlyList<object?> items, string end)
        {
            sb.Append(start);
            for (int i = 0; i < items.Count; i++)
            {
                if (i > 0) sb.Append(", ");
                Write(sb, items[i], true);
            }
            sb.Append(end);
        }
    }
}
