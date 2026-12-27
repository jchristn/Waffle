namespace Waffle.Generators.Code.Script
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text;

    /// <summary>
    /// Operators, built-in functions and methods of scripts. Not thread safe.
    /// </summary>
    internal sealed class ScriptLibrary
    {
        internal static readonly HashSet<string> Functions = new HashSet<string>(StringComparer.Ordinal)
        {
            "len", "range", "min", "max", "sum", "sorted", "abs", "int", "float", "str", "repr", "bool", "list", "tuple", "set", "dict", "enumerate", "zip", "reversed", "any", "all", "map", "filter", "ord", "chr", "divmod", "pow", "round", "print", "frozenset", "isinstance", "iter", "next", "bin"
        };

        private readonly ScriptInterpreter _Run;

        internal ScriptLibrary(ScriptInterpreter run)
        {
            _Run = run;
        }

        internal object? Unary(string sign, object? v)
        {
            long n;
            if (sign == "not") return !ScriptValues.True(v);
            if (ScriptValues.Whole(v, out n)) return sign == "-" ? checked(-n) : sign == "~" ? ~n : n;
            if (v is double d && sign != "~") return sign == "-" ? -d : d;
            throw new ScriptException("'" + sign + "' does not work on a " + ScriptValues.Type(v));
        }

        internal bool Compare(string sign, object? a, object? b)
        {
            if (!sign.StartsWith("is", StringComparison.Ordinal))
            {
                _Run.Weigh(a);
                _Run.Weigh(b);
            }
            switch (sign)
            {
                case "==": return ScriptValues.Same(a, b);
                case "!=": return !ScriptValues.Same(a, b);
                case "is": return a == null || b == null || a is bool || b is bool ? (a == null) == (b == null) && ScriptValues.Type(a) == ScriptValues.Type(b) && ScriptValues.Same(a, b) : a is long || a is string ? ScriptValues.Same(a, b) : ReferenceEquals(a, b);
                case "is not": return !Compare("is", a, b);
                case "in": return Contains(b, a);
                case "not in": return !Contains(b, a);
            }
            if (a is ScriptDict x && b is ScriptDict y && x.IsSet && y.IsSet)
            {
                bool inside = sign[0] == '<' ? Inside(x, y) : Inside(y, x);
                return inside && (sign.Length > 1 || x.Count != y.Count);
            }
            if ((a is double p && Double.IsNaN(p)) || (b is double q && Double.IsNaN(q))) return false;
            int order = ScriptValues.Compare(a, b);
            return sign == "<" ? order < 0 : sign == "<=" ? order <= 0 : sign == ">" ? order > 0 : order >= 0;
        }

        private static bool Inside(ScriptDict a, ScriptDict b)
        {
            return a.Items().All(i => b.Find(i.Key, out _));
        }

        private bool Contains(object? holder, object? item)
        {
            if (holder is ScriptDict d) return d.Find(item, out _);
            if (holder is string s) return s.Contains(item as string ?? throw new ScriptException("only a text can be in a text"), StringComparison.Ordinal);
            if (holder is ScriptRange r)
            {
                long n;
                if (!ScriptValues.Whole(item, out n)) return false;
                return r.Count > 0 && (n - r.Start) % r.Step == 0 && (n - r.Start) / r.Step >= 0 && (n - r.Start) / r.Step < r.Count;
            }
            return _Run.Each(holder).Any(x => ScriptValues.Same(x, item));
        }

        // += and the like, which change a list or set in place.
        internal object? Change(string sign, object? a, object? b)
        {
            if (sign == "+" && a is List<object?> l)
            {
                List<object?> more = _Run.ToList(b);
                _Run.Room(l.Count + more.Count);
                l.AddRange(more);
                return l;
            }
            if (a is ScriptDict x && b is ScriptDict y && x.IsSet && y.IsSet)
            {
                ScriptDict result = (ScriptDict)Binary(sign, a, b)!;
                List<KeyValuePair<object?, object?>> items = result.Items();
                x.Clear();
                foreach (KeyValuePair<object?, object?> i in items) x.Set(i.Key, null);
                return x;
            }
            return Binary(sign, a, b);
        }

        internal object? Binary(string sign, object? a, object? b)
        {
            long m;
            long n;
            double x;
            double y;
            if (ScriptValues.Whole(a, out m) && ScriptValues.Whole(b, out n)) return Limited(Whole(sign, m, n));
            if (ScriptValues.Real(a, out x) && ScriptValues.Real(b, out y)) return Real(sign, x, y);
            if (sign == "+")
            {
                _Run.Work(Size(a) + Size(b));
                if (a is string s && b is string t) return Checked(s + t);
                if (a is List<object?> k && b is List<object?> l)
                {
                    _Run.Room(k.Count + l.Count);
                    return k.Concat(l).ToList();
                }
                if (a is object?[] p && b is object?[] q)
                {
                    _Run.Room(p.Length + q.Length);
                    return p.Concat(q).ToArray();
                }
            }
            if (sign == "*")
            {
                if (ScriptValues.Whole(a, out m)) return Repeat(b, m);
                if (ScriptValues.Whole(b, out n)) return Repeat(a, n);
            }
            if (a is ScriptDict c && b is ScriptDict d && (c.IsSet && d.IsSet || sign == "|"))
            {
                if (c.IsSet == d.IsSet)
                {
                    _Run.Work(c.Count + d.Count);
                    ScriptDict ret = new ScriptDict(c.IsSet);
                    foreach (KeyValuePair<object?, object?> i in c.Items())
                        if (sign == "|" || (sign == "&") == d.Find(i.Key, out _)) ret.Set(i.Key, i.Value);
                    if (sign == "|" || sign == "^")
                        foreach (KeyValuePair<object?, object?> i in d.Items())
                            if (sign == "|" || !c.Find(i.Key, out _)) ret.Set(i.Key, i.Value);
                    if (sign == "|" || sign == "^" || sign == "&" || sign == "-") return ret;
                }
            }
            throw new ScriptException("'" + sign + "' does not work on " + ScriptValues.Type(a) + " and " + ScriptValues.Type(b));
        }

        private object? Whole(string sign, long a, long b)
        {
            switch (sign)
            {
                case "+": return checked(a + b);
                case "-": return checked(a - b);
                case "*": return checked(a * b);
                case "/": return b == 0 ? throw new ScriptException("division by zero") : (double)a / b;
                case "//":
                    if (b == 0) throw new ScriptException("division by zero");
                    long q = checked(a / b);
                    return a % b != 0 && (a < 0) != (b < 0) ? q - 1 : q;
                case "%":
                    if (b == 0) throw new ScriptException("division by zero");
                    long r = b == -1 ? 0 : a % b;
                    return r != 0 && (r < 0) != (b < 0) ? r + b : r;
                case "**":
                    if (b < 0) return a == 0 ? throw new ScriptException("division by zero") : Math.Pow(a, b);
                    if (b > 64 && (a > 1 || a < -1)) throw new ScriptException("a number is too large");
                    long power = a == 0 && b > 0 ? 0 : 1;
                    for (long i = 0; i < (a == 0 ? 0 : a == 1 ? 0 : a == -1 ? b % 2 : b); i++) power = checked(power * a);
                    return power;
                case "&": return a & b;
                case "|": return a | b;
                case "^": return a ^ b;
                case ">>": return b < 0 ? throw new ScriptException("a shift is negative") : a >> (int)Math.Min(b, 63);
                case "<<": return b < 0 || b > 62 ? throw new ScriptException("a number is too large") : Limited(checked(a * (1L << (int)b)));
                default: throw new ScriptException("'" + sign + "' does not work on numbers");
            }
        }

        private static object? Real(string sign, double a, double b)
        {
            if ((sign == "/" || sign == "//" || sign == "%") && b == 0) throw new ScriptException("division by zero");
            switch (sign)
            {
                case "+": return a + b;
                case "-": return a - b;
                case "*": return a * b;
                case "/": return a / b;
                case "//": return Math.Floor(a / b);
                case "%": return a - b * Math.Floor(a / b);
                case "**": return Math.Pow(a, b);
                default: throw new ScriptException("'" + sign + "' does not work on decimal numbers");
            }
        }

        private static object? Limited(object? v)
        {
            if (v is long n && (n > ScriptValues.MaxNumber || n < -ScriptValues.MaxNumber)) throw new ScriptException("a number is too large");
            return v;
        }

        private object? Repeat(object? v, long times)
        {
            times = Math.Max(0, times);
            long size = v is string s ? s.Length : ScriptValues.Sequence(v)?.Count ?? throw new ScriptException("'*' does not work on a " + ScriptValues.Type(v));
            if (size == 0) times = 0;
            if (times > ScriptInterpreter.MaxItems) throw new ScriptException("a text or list is too long");
            _Run.Room(size * times);
            if (v is string text) return Checked(String.Concat(Enumerable.Repeat(text, (int)times)));
            IEnumerable<object?> items = Enumerable.Repeat(ScriptValues.Sequence(v)!, (int)times).SelectMany(i => i);
            return v is List<object?> ? items.ToList() : items.ToArray();
        }

        private static string Checked(string text)
        {
            return text.Length <= ScriptInterpreter.MaxText ? text : throw new ScriptException("a text is too long");
        }

        private static long Size(object? v)
        {
            return v is string s ? s.Length / 16 : v is List<object?> l ? l.Count : v is object?[] t ? t.Length : v is ScriptDict d ? d.Count : 0;
        }

        internal object? Item(object? holder, object? key)
        {
            if (holder is ScriptDict d)
            {
                object? value;
                if (d.IsSet) throw new ScriptException("a set has no items by position");
                return d.Find(key, out value) ? value : throw new ScriptException("the dict has no key " + ScriptValues.Text(key, true));
            }
            if (holder is ScriptRange r) holder = _Run.ToList(r);
            if (key is ScriptSlice slice)
            {
                List<int> at = slice.Positions(Length(holder));
                _Run.Room(at.Count);
                if (holder is string s) return String.Concat(at.Select(i => s[i]));
                IReadOnlyList<object?> items = ScriptValues.Sequence(holder)!;
                return holder is List<object?> ? at.Select(i => items[i]).ToList() : at.Select(i => items[i]).ToArray();
            }
            int position = Position(key, Length(holder));
            return holder is string text ? text[position].ToString() : ScriptValues.Sequence(holder)![position];
        }

        private static int Length(object? v)
        {
            return v is string s ? s.Length : ScriptValues.Sequence(v)?.Count ?? throw new ScriptException("a " + ScriptValues.Type(v) + " has no items by position");
        }

        private static int Position(object? key, int length)
        {
            long n = ScriptValues.Whole(key, "a position");
            if (n < 0) n += length;
            return n >= 0 && n < length ? (int)n : throw new ScriptException("the position is out of range");
        }

        internal void Store(object? holder, object? key, object? value)
        {
            if (holder is ScriptDict d && !d.IsSet)
            {
                _Run.Room(1);
                if (d.Count >= ScriptInterpreter.MaxItems) throw new ScriptException("a dict is too long");
                d.Set(key, value);
                return;
            }
            if (holder is not List<object?> l) throw new ScriptException("cannot store an item in a " + ScriptValues.Type(holder));
            if (key is not ScriptSlice slice)
            {
                l[Position(key, l.Count)] = value;
                return;
            }
            List<object?> items = _Run.ToList(value);
            List<int> at = slice.Positions(l.Count);
            if (slice.Simple)
            {
                int first = slice.First(l.Count);
                _Run.Room(l.Count + items.Count);
                l.RemoveRange(first, at.Count);
                l.InsertRange(first, items);
                return;
            }
            if (at.Count != items.Count) throw new ScriptException("a slice with a step needs as many values as it has places");
            for (int i = 0; i < at.Count; i++) l[at[i]] = items[i];
        }

        internal void Delete(object? holder, object? key)
        {
            if (holder is ScriptDict d && !d.IsSet)
            {
                if (!d.Remove(key)) throw new ScriptException("the dict has no key " + ScriptValues.Text(key, true));
                return;
            }
            if (holder is not List<object?> l) throw new ScriptException("cannot delete an item of a " + ScriptValues.Type(holder));
            _Run.Work(l.Count);
            if (key is ScriptSlice slice)
                foreach (int i in slice.Positions(l.Count).OrderByDescending(i => i)) l.RemoveAt(i);
            else l.RemoveAt(Position(key, l.Count));
        }

        internal object? Function(string name, List<object?> a, Dictionary<string, object?>? named)
        {
            object? key = null;
            named?.TryGetValue("key", out key);
            switch (name)
            {
                case "min":
                case "max":
                    Count(name, a, 1, Int32.MaxValue);
                    Named(name, named, "key", "default");
                    List<object?> items = a.Count == 1 ? _Run.ToList(a[0]) : a;
                    if (items.Count < 1) return named != null && named.ContainsKey("default") ? named["default"] : throw new ScriptException(name + " of nothing");
                    List<object?> keys = key == null ? items : items.Select(i => _Run.Invoke(key, new List<object?> { i }, null)).ToList();
                    int best = 0;
                    for (int i = 1; i < keys.Count; i++)
                        if (Compare(name == "min" ? "<" : ">", keys[i], keys[best])) best = i;
                    return items[best];
                case "sorted":
                    Count(name, a, 1, 1);
                    return Sorted(_Run.ToList(a[0]), named);
                case "enumerate":
                    Count(name, a, 1, 2);
                    Named(name, named, "start");
                    long start = a.Count > 1 ? ScriptValues.Whole(a[1], "start") : named != null ? ScriptValues.Whole(named["start"], "start") : 0;
                    return _Run.ToList(a[0]).Select((v, i) => (object?)new object?[] { start + i, v }).ToList();
                case "sum":
                    Count(name, a, 1, 2);
                    Named(name, named, "start");
                    object? total = a.Count > 1 ? a[1] : named != null ? named["start"] : 0L;
                    if (total is string) throw new ScriptException("sum does not join texts");
                    foreach (object? v in _Run.Each(a[0])) total = Binary("+", total, v);
                    return total;
                case "print": return null;
            }
            Named(name, named);
            switch (name)
            {
                case "len":
                    Count(name, a, 1, 1);
                    return a[0] is ScriptDict d ? d.Count : a[0] is ScriptRange r ? r.Count : (long)Length(a[0]);
                case "range":
                    Count(name, a, 1, 3);
                    List<long> n = a.Select(v => ScriptValues.Whole(v, "a limit of a range")).ToList();
                    return n.Count == 1 ? new ScriptRange(0, n[0], 1) : new ScriptRange(n[0], n[1], n.Count > 2 ? n[2] : 1);
                case "abs":
                    Count(name, a, 1, 1);
                    return a[0] is double x ? (object?)Math.Abs(x) : Math.Abs(ScriptValues.Whole(a[0], "the value for abs"));
                case "int": return ToWhole(a);
                case "float":
                    Count(name, a, 0, 1);
                    double real;
                    if (a.Count < 1) return 0.0;
                    if (ScriptValues.Real(a[0], out real)) return real;
                    string f = (a[0] as string ?? throw new ScriptException("float does not take a " + ScriptValues.Type(a[0]))).Trim().ToLowerInvariant();
                    if (f == "inf" || f == "+inf" || f == "infinity") return Double.PositiveInfinity;
                    if (f == "-inf" || f == "-infinity") return Double.NegativeInfinity;
                    return Double.TryParse(f, NumberStyles.Float, CultureInfo.InvariantCulture, out real) ? real : throw new ScriptException("not a number: " + f);
                case "str":
                case "repr":
                    Count(name, a, 0, 1);
                    _Run.Weigh(a.FirstOrDefault());
                    string text = a.Count < 1 ? "" : Checked(ScriptValues.Text(a[0], name == "repr"));
                    _Run.Work(text.Length);
                    return text;
                case "bool":
                    Count(name, a, 0, 1);
                    return a.Count > 0 && ScriptValues.True(a[0]);
                case "list":
                    Count(name, a, 0, 1);
                    return a.Count < 1 ? new List<object?>() : _Run.ToList(a[0]);
                case "tuple":
                    Count(name, a, 0, 1);
                    return a.Count < 1 ? Array.Empty<object?>() : _Run.ToList(a[0]).ToArray();
                case "set":
                case "frozenset":
                    Count(name, a, 0, 1);
                    ScriptDict set = new ScriptDict(true);
                    if (a.Count > 0) foreach (object? v in _Run.ToList(a[0])) set.Set(v, null);
                    return set;
                case "dict":
                    Count(name, a, 0, 1);
                    ScriptDict dict = new ScriptDict(false);
                    if (a.Count > 0) Merge(dict, a[0]);
                    return dict;
                case "isinstance":
                    Count(name, a, 2, 2);
                    string type = ScriptValues.Type(a[0]);
                    return (a[1] as object?[] ?? new object?[] { a[1] }).Any(t => t is ScriptFunction f2 && f2.Node == null && (f2.Name == type || (f2.Name == "int" && type == "bool")));
                case "iter":
                    // Generators are lists here, and next takes the first item off.
                    Count(name, a, 1, 1);
                    return _Run.ToList(a[0]);
                case "next":
                    Count(name, a, 1, 2);
                    if (a[0] is not List<object?> rest) throw new ScriptException("next needs an iterator");
                    if (rest.Count < 1) return a.Count > 1 ? a[1] : throw new ScriptException("next of nothing");
                    return Method(rest, "pop", new List<object?> { 0L }, null);
                case "bin":
                    Count(name, a, 1, 1);
                    long bits = ScriptValues.Whole(a[0], "the value for bin");
                    return (bits < 0 ? "-0b" : "0b") + Convert.ToString(Math.Abs(bits), 2);
                case "zip":
                    List<List<object?>> lists = a.Select(_Run.ToList).ToList();
                    return Enumerable.Range(0, lists.Count < 1 ? 0 : lists.Min(l => l.Count)).Select(i => (object?)lists.Select(l => l[i]).ToArray()).ToList();
                case "reversed":
                    Count(name, a, 1, 1);
                    List<object?> back = _Run.ToList(a[0]);
                    back.Reverse();
                    return back;
                case "any":
                    Count(name, a, 1, 1);
                    return _Run.Each(a[0]).Any(ScriptValues.True);
                case "all":
                    Count(name, a, 1, 1);
                    return _Run.Each(a[0]).All(ScriptValues.True);
                case "map":
                    Count(name, a, 2, 9);
                    List<List<object?>> inputs = a.Skip(1).Select(_Run.ToList).ToList();
                    return Enumerable.Range(0, inputs.Min(l => l.Count)).Select(i => _Run.Invoke(a[0], inputs.Select(l => l[i]).ToList(), null)).ToList();
                case "filter":
                    Count(name, a, 2, 2);
                    return _Run.ToList(a[1]).Where(v => ScriptValues.True(a[0] == null ? v : _Run.Invoke(a[0], new List<object?> { v }, null))).ToList();
                case "ord":
                    Count(name, a, 1, 1);
                    return a[0] is string c && c.Length == 1 ? (long)c[0] : throw new ScriptException("ord needs one character");
                case "chr":
                    Count(name, a, 1, 1);
                    long code = ScriptValues.Whole(a[0], "the value for chr");
                    return code >= 0 && code < 0xD800 ? ((char)code).ToString() : throw new ScriptException("chr is out of range");
                case "divmod":
                    Count(name, a, 2, 2);
                    return new object?[] { Binary("//", a[0], a[1]), Binary("%", a[0], a[1]) };
                case "pow":
                    Count(name, a, 2, 3);
                    return a.Count == 2 ? Binary("**", a[0], a[1]) : PowerOf(ScriptValues.Whole(a[0], "a power"), ScriptValues.Whole(a[1], "a power"), ScriptValues.Whole(a[2], "a power"));
                case "round":
                    Count(name, a, 1, 2);
                    double value;
                    if (a.Count == 1 && ScriptValues.Whole(a[0], out long whole)) return whole;
                    if (!ScriptValues.Real(a[0], out value)) throw new ScriptException("round needs a number");
                    return a.Count == 1 ? Cast(Math.Round(value, MidpointRounding.ToEven)) : Rounded(value, (int)Math.Clamp(ScriptValues.Whole(a[1], "the digits"), 0, 15));
                default: throw new ScriptException("there is no function " + name);
            }
        }

        private static object? PowerOf(long value, long exponent, long modulus)
        {
            if (modulus <= 0 || exponent < 0) throw new ScriptException("pow needs a positive modulus and an exponent of at least 0");
            return (long)System.Numerics.BigInteger.ModPow(((value % modulus) + modulus) % modulus, exponent, modulus);
        }

        private static object? ToWhole(List<object?> a)
        {
            Count("int", a, 0, 2);
            if (a.Count < 1) return 0L;
            if (a.Count == 1 && ScriptValues.Whole(a[0], out long n)) return n;
            if (a.Count == 1 && a[0] is double d) return Cast(Math.Truncate(d));
            string s = (a[0] as string ?? throw new ScriptException("int does not take a " + ScriptValues.Type(a[0]))).Trim();
            long radix = a.Count > 1 ? ScriptValues.Whole(a[1], "the base") : 10;
            if (radix < 2 || radix > 36) throw new ScriptException("the base must be from 2 to 36");
            bool minus = s.StartsWith('-');
            string digits = minus || s.StartsWith('+') ? s.Substring(1) : s;
            if (digits.Length < 1) throw new ScriptException("not a whole number: " + s);
            long ret = 0;
            foreach (char c in digits.ToLowerInvariant())
            {
                int digit = Char.IsAsciiDigit(c) ? c - '0' : Char.IsAsciiLetter(c) ? c - 'a' + 10 : 99;
                if (digit >= radix) throw new ScriptException("not a whole number: " + s);
                ret = checked(ret * radix + digit);
            }
            return Limited(minus ? -ret : ret);
        }

        // To the nearest decimal of the exact value, so 2.675 becomes 2.67; a true half goes to the even digit.
        private static object? Rounded(double value, int digits)
        {
            double halves = value * Math.Pow(2, digits + 1);
            if (Double.IsInfinity(value) || Math.Abs(value) > 1e15 || Math.Floor(halves) == halves) return Math.Round(value, digits, MidpointRounding.ToEven);
            return Double.Parse(value.ToString("F" + digits, CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);
        }

        private static object? Cast(double d)
        {
            return Math.Abs(d) < ScriptValues.MaxNumber ? (long)d : throw new ScriptException("a number is too large");
        }

        private void Merge(ScriptDict dict, object? from)
        {
            if (from is ScriptDict d && !d.IsSet)
            {
                _Run.Room(dict.Count + d.Count);
                foreach (KeyValuePair<object?, object?> i in d.Items()) dict.Set(i.Key, i.Value);
                return;
            }
            foreach (object? pair in _Run.ToList(from))
            {
                List<object?> two = _Run.ToList(pair);
                if (two.Count != 2) throw new ScriptException("a dict needs pairs");
                dict.Set(two[0], two[1]);
            }
        }

        // Merge sort, which keeps the order of equal items.
        private List<object?> Sorted(List<object?> items, Dictionary<string, object?>? named)
        {
            Named("sort", named, "key", "reverse");
            object? key = null;
            object? reverse = null;
            named?.TryGetValue("key", out key);
            named?.TryGetValue("reverse", out reverse);
            bool down = ScriptValues.True(reverse);
            List<object?> keys = key == null ? items : items.Select(i => _Run.Invoke(key, new List<object?> { i }, null)).ToList();
            int[] order = Enumerable.Range(0, items.Count).ToArray();
            int[] merged = new int[order.Length];
            for (int width = 1; width < order.Length; width *= 2)
            {
                for (int from = 0; from < order.Length; from += 2 * width)
                {
                    int middle = Math.Min(from + width, order.Length);
                    int end = Math.Min(from + 2 * width, order.Length);
                    int left = from;
                    int right = middle;
                    for (int i = from; i < end; i++)
                    {
                        _Run.Work(1);
                        bool second = left >= middle || (right < end && Compare(down ? ">" : "<", keys[order[right]], keys[order[left]]));
                        merged[i] = second ? order[right++] : order[left++];
                    }
                }
                int[] swap = order;
                order = merged;
                merged = swap;
            }
            return order.Select(i => items[i]).ToList();
        }

        internal object? Method(object? target, string name, List<object?> a, Dictionary<string, object?>? named)
        {
            if (target is List<object?> l && name == "sort")
            {
                Count(name, a, 0, 0);
                List<object?> sorted = Sorted(new List<object?>(l), named);
                l.Clear();
                l.AddRange(sorted);
                return null;
            }
            Named(name, named);
            if (target is ScriptFunction owner && owner.Node == null && !owner.Method)
            {
                // str.lower(x) is x.lower().
                Count(name, a, 1, 9);
                if (owner.Name == "dict" && name == "fromkeys")
                {
                    ScriptDict keys = new ScriptDict(false);
                    foreach (object? k in _Run.ToList(a[0])) keys.Set(k, a.Count > 1 ? a[1] : null);
                    return keys;
                }
                if (ScriptValues.Type(a[0]) != owner.Name) throw new ScriptException(owner.Name + "." + name + " does not take a " + ScriptValues.Type(a[0]));
                return Method(a[0], name, a.Skip(1).ToList(), null);
            }
            if (target is long number && name == "bit_length") return number == 0 ? 0L : 64L - System.Numerics.BitOperations.LeadingZeroCount((ulong)Math.Abs(number));
            if (target is double real && name == "is_integer") return Math.Floor(real) == real;
            object? ret;
            bool known = target is string s ? OfText(s, name, a, out ret) : target is List<object?> || target is object?[] ? OfList(target, name, a, out ret) : target is ScriptDict d ? (d.IsSet ? OfSet(d, name, a, out ret) : OfDict(d, name, a, out ret)) : None(out ret);
            return known ? Limited(ret) : throw new ScriptException("a " + ScriptValues.Type(target) + " has no method " + name + " in this language");
        }

        private static bool None(out object? ret)
        {
            ret = null;
            return false;
        }

        private bool OfList(object? target, string name, List<object?> a, out object? ret)
        {
            ret = null;
            IReadOnlyList<object?> items = ScriptValues.Sequence(target)!;
            if (name == "count" || name == "index")
            {
                Count(name, a, 1, name == "count" ? 1 : 2);
                _Run.Weigh(items);
                _Run.Weigh(a[0]);
                if (name == "count") ret = (long)items.Count(i => ScriptValues.Same(i, a[0]));
                else
                {
                    long at = a.Count > 1 ? ScriptValues.Whole(a[1], "a position") : 0;
                    for (int i = (int)Math.Clamp(at, 0, items.Count); i < items.Count && ret == null; i++)
                        if (ScriptValues.Same(items[i], a[0])) ret = (long)i;
                    if (ret == null) throw new ScriptException("the value is not in the list");
                }
                return true;
            }
            if (target is not List<object?> l) return false;
            switch (name)
            {
                case "append":
                    Count(name, a, 1, 1);
                    if (l.Count >= ScriptInterpreter.MaxItems) throw new ScriptException("a list is too long");
                    l.Add(a[0]);
                    return true;
                case "extend":
                    Count(name, a, 1, 1);
                    Change("+", l, a[0]);
                    return true;
                case "insert":
                    Count(name, a, 2, 2);
                    _Run.Room(l.Count + 1);
                    long to = ScriptValues.Whole(a[0], "a position");
                    l.Insert((int)Math.Clamp(to < 0 ? to + l.Count : to, 0, l.Count), a[1]);
                    return true;
                case "pop":
                    Count(name, a, 0, 1);
                    if (l.Count < 1) throw new ScriptException("pop from an empty list");
                    int position = a.Count > 0 ? Position(a[0], l.Count) : l.Count - 1;
                    _Run.Work((l.Count - position) / 16);
                    ret = l[position];
                    l.RemoveAt(position);
                    return true;
                case "remove":
                    Count(name, a, 1, 1);
                    _Run.Weigh(l);
                    _Run.Weigh(a[0]);
                    int found = l.FindIndex(i => ScriptValues.Same(i, a[0]));
                    if (found < 0) throw new ScriptException("the value is not in the list");
                    l.RemoveAt(found);
                    return true;
                case "reverse":
                    Count(name, a, 0, 0);
                    _Run.Work(l.Count);
                    l.Reverse();
                    return true;
                case "clear":
                    Count(name, a, 0, 0);
                    l.Clear();
                    return true;
                case "copy":
                    Count(name, a, 0, 0);
                    _Run.Room(l.Count);
                    ret = new List<object?>(l);
                    return true;
                default: return false;
            }
        }

        private bool OfDict(ScriptDict d, string name, List<object?> a, out object? ret)
        {
            ret = null;
            _Run.Work(name == "items" || name == "keys" || name == "values" || name == "copy" ? d.Count : 1);
            switch (name)
            {
                case "get":
                    Count(name, a, 1, 2);
                    if (!d.Find(a[0], out ret)) ret = a.Count > 1 ? a[1] : null;
                    return true;
                case "items":
                    ret = d.Items().Select(i => (object?)new object?[] { i.Key, i.Value }).ToList();
                    return true;
                case "keys":
                    ret = d.Items().Select(i => i.Key).ToList();
                    return true;
                case "values":
                    ret = d.Items().Select(i => i.Value).ToList();
                    return true;
                case "setdefault":
                    Count(name, a, 1, 2);
                    if (d.Find(a[0], out ret)) return true;
                    ret = a.Count > 1 ? a[1] : null;
                    Store(d, a[0], ret);
                    return true;
                case "pop":
                    Count(name, a, 1, 2);
                    if (!d.Find(a[0], out ret)) ret = a.Count > 1 ? a[1] : throw new ScriptException("the dict has no key " + ScriptValues.Text(a[0], true));
                    d.Remove(a[0]);
                    return true;
                case "update":
                    Count(name, a, 1, 1);
                    Merge(d, a[0]);
                    return true;
                case "clear":
                    d.Clear();
                    return true;
                case "copy":
                    ScriptDict copy = new ScriptDict(false);
                    Merge(copy, d);
                    ret = copy;
                    return true;
                default: return false;
            }
        }

        private bool OfSet(ScriptDict d, string name, List<object?> a, out object? ret)
        {
            ret = null;
            switch (name)
            {
                case "add":
                    Count(name, a, 1, 1);
                    if (d.Count >= ScriptInterpreter.MaxItems) throw new ScriptException("a set is too long");
                    d.Set(a[0], null);
                    return true;
                case "remove":
                case "discard":
                    Count(name, a, 1, 1);
                    if (!d.Remove(a[0]) && name == "remove") throw new ScriptException("the value is not in the set");
                    return true;
                case "clear":
                    d.Clear();
                    return true;
                case "copy":
                case "union":
                case "update":
                case "intersection":
                case "difference":
                case "symmetric_difference":
                case "issubset":
                case "issuperset":
                case "isdisjoint":
                    ScriptDict value = d;
                    foreach (object? o in name == "copy" ? new List<object?> { new List<object?>() } : a)
                    {
                        ScriptDict other = (ScriptDict)Function("set", new List<object?> { o }, null)!;
                        if (name == "issubset") ret = Compare("<=", d, other);
                        else if (name == "issuperset") ret = Compare(">=", d, other);
                        else if (name == "isdisjoint") ret = ((ScriptDict)Binary("&", d, other)!).Count == 0;
                        else value = (ScriptDict)Binary(name == "intersection" ? "&" : name == "difference" ? "-" : name == "symmetric_difference" ? "^" : "|", value, other)!;
                    }
                    if (ret != null) return true;
                    if (name != "update")
                    {
                        ret = ReferenceEquals(value, d) ? Binary("|", d, new ScriptDict(true)) : value;
                        return true;
                    }
                    foreach (KeyValuePair<object?, object?> i in value.Items()) d.Set(i.Key, null);
                    return true;
                default: return false;
            }
        }

        private bool OfText(string s, string name, List<object?> a, out object? ret)
        {
            ret = null;
            _Run.Work(s.Length / 8 + 1);
            switch (name)
            {
                case "join":
                    Count(name, a, 1, 1);
                    StringBuilder sb = new StringBuilder();
                    string between = "";
                    foreach (object? v in _Run.Each(a[0]))
                    {
                        sb.Append(between).Append(v as string ?? throw new ScriptException("join needs texts, not " + ScriptValues.Type(v)));
                        between = s;
                        if (sb.Length > ScriptInterpreter.MaxText) throw new ScriptException("a text is too long");
                    }
                    ret = sb.ToString();
                    return true;
                case "split":
                    Count(name, a, 0, 2);
                    int most = a.Count > 1 ? (int)Math.Clamp(ScriptValues.Whole(a[1], "the number of splits"), -1, ScriptInterpreter.MaxText) : -1;
                    if (a.Count > 0 && a[0] != null) ret = Texts(Word(a[0]).Length < 1 ? throw new ScriptException("the separator is empty") : most < 0 ? s.Split(Word(a[0])) : s.Split(Word(a[0]), most + 1));
                    else if (most < 0) ret = Texts(s.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
                    else throw new ScriptException("split with a limit needs a separator");
                    return true;
                case "strip":
                case "lstrip":
                case "rstrip":
                    Count(name, a, 0, 1);
                    char[]? edge = a.Count > 0 && a[0] != null ? Word(a[0]).ToCharArray() : null;
                    ret = name == "strip" ? s.Trim(edge) : name == "lstrip" ? s.TrimStart(edge) : s.TrimEnd(edge);
                    return true;
                case "startswith":
                case "endswith":
                    Count(name, a, 1, 1);
                    ret = (a[0] is object?[] many ? many.Select(Word) : new string[] { Word(a[0]) }).Any(w => name == "startswith" ? s.StartsWith(w, StringComparison.Ordinal) : s.EndsWith(w, StringComparison.Ordinal));
                    return true;
                case "find":
                case "index":
                case "rfind":
                    Count(name, a, 1, 2);
                    int from = a.Count > 1 ? (int)Math.Clamp(ScriptValues.Whole(a[1], "a position"), 0, s.Length) : 0;
                    long at = name == "rfind" ? s.LastIndexOf(Word(a[0]), StringComparison.Ordinal) : s.IndexOf(Word(a[0]), from, StringComparison.Ordinal);
                    ret = at < 0 && name == "index" ? throw new ScriptException("the text is not found") : at;
                    return true;
                case "partition":
                    Count(name, a, 1, 1);
                    int cut = s.IndexOf(Word(a[0]), StringComparison.Ordinal);
                    ret = cut < 0 ? new object?[] { s, "", "" } : new object?[] { s.Substring(0, cut), a[0], s.Substring(cut + Word(a[0]).Length) };
                    return true;
                case "zfill":
                case "ljust":
                case "rjust":
                    Count(name, a, 1, name == "zfill" ? 1 : 2);
                    int width = (int)Math.Clamp(ScriptValues.Whole(a[0], "a width"), 0, ScriptInterpreter.MaxText);
                    char fill = a.Count > 1 ? (Word(a[1]).Length == 1 ? Word(a[1])[0] : throw new ScriptException("the fill must be one character")) : name == "zfill" ? '0' : ' ';
                    int sign = name == "zfill" && s.Length > 0 && (s[0] == '-' || s[0] == '+') ? 1 : 0;
                    ret = name == "ljust" ? s.PadRight(width, fill) : s.Substring(0, sign) + s.Substring(sign).PadLeft(Math.Max(0, width - sign), fill);
                    return true;
                case "count":
                    Count(name, a, 1, 1);
                    string part = Word(a[0]);
                    ret = part.Length < 1 ? s.Length + 1L : (long)(s.Split(part).Length - 1);
                    return true;
                case "replace":
                    Count(name, a, 2, 2);
                    string old = Word(a[0]);
                    if (old.Length < 1) throw new ScriptException("the text to replace is empty");
                    if ((long)s.Length / old.Length * Word(a[1]).Length + s.Length > 10L * ScriptInterpreter.MaxText) throw new ScriptException("a text is too long");
                    ret = Checked(s.Replace(old, Word(a[1]), StringComparison.Ordinal));
                    _Run.Work(((string)ret).Length / 8);
                    return true;
            }
            Count(name, a, 0, 0);
            switch (name)
            {
                case "lower": ret = s.ToLowerInvariant(); return true;
                case "upper": ret = s.ToUpperInvariant(); return true;
                case "swapcase": ret = String.Concat(s.Select(c => Char.IsUpper(c) ? Char.ToLowerInvariant(c) : Char.ToUpperInvariant(c))); return true;
                case "capitalize": ret = s.Length < 1 ? "" : s.Substring(0, 1).ToUpperInvariant() + s.Substring(1).ToLowerInvariant(); return true;
                case "isdigit":
                case "isnumeric":
                case "isdecimal": ret = s.Length > 0 && s.All(Char.IsDigit); return true;
                case "isalpha": ret = s.Length > 0 && s.All(Char.IsLetter); return true;
                case "isalnum": ret = s.Length > 0 && s.All(Char.IsLetterOrDigit); return true;
                case "isspace": ret = s.Length > 0 && s.All(Char.IsWhiteSpace); return true;
                case "islower": ret = s.Any(Char.IsLower) && !s.Any(Char.IsUpper); return true;
                case "isupper": ret = s.Any(Char.IsUpper) && !s.Any(Char.IsLower); return true;
                default: return false;
            }
        }

        private List<object?> Texts(string[] parts)
        {
            _Run.Room(parts.Length);
            return parts.Select(p => (object?)p).ToList();
        }

        private static string Word(object? v)
        {
            return v as string ?? throw new ScriptException("expected a text, not " + ScriptValues.Type(v));
        }

        private static void Count(string name, List<object?> a, int least, int most)
        {
            if (a.Count < least || a.Count > most) throw new ScriptException(name + " does not take " + a.Count + " arguments");
        }

        private static void Named(string name, Dictionary<string, object?>? named, params string[] allowed)
        {
            string? wrong = named?.Keys.FirstOrDefault(k => !allowed.Contains(k));
            if (wrong != null) throw new ScriptException(name + " has no argument " + wrong);
        }
    }
}
