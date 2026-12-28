namespace Waffle.Benchmarks.Tasks
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Numerics;
    using System.Text.Json;
    using System.Text.RegularExpressions;
    using Waffle.Benchmarks.Text;
    using Waffle.Cases;

    /// <summary>
    /// The AST checker of the Berkeley Function Calling Leaderboard for Python functions, translated from ast_checker.py. Its quirks are kept.
    /// </summary>
    internal static class BfclChecker
    {
        private const string _String = "str";
        private const string _Integer = "int";
        private const string _Float = "float";
        private const string _List = "list";
        private const string _Dictionary = "dict";
        private static readonly Dictionary<string, string> _Types = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["string"] = _String, ["integer"] = _Integer, ["float"] = _Float, ["boolean"] = "bool", ["array"] = _List, ["tuple"] = _List, ["dict"] = _Dictionary, ["any"] = _String
        };
        private static readonly Regex _Ignored = PythonText.Pattern(@"[ ,./\-_*^]");

        // Interfaces do not allow a dot in a name, so the official code replaces it on both sides.
        internal static string Name(string name)
        {
            ArgumentNullException.ThrowIfNull(name);
            return name.Replace('.', '_');
        }

        // Null when the arguments of a call are not a JSON object.
        internal static List<KeyValuePair<string, JsonElement>>? Read(IReadOnlyList<ToolCall> calls)
        {
            ArgumentNullException.ThrowIfNull(calls);
            List<KeyValuePair<string, JsonElement>> ret = new List<KeyValuePair<string, JsonElement>>();
            foreach (ToolCall call in calls)
            {
                try
                {
                    using (JsonDocument doc = JsonText.Parse(call.ArgumentsJson))
                    {
                        if (doc.RootElement.ValueKind != JsonValueKind.Object) return null;
                        ret.Add(new KeyValuePair<string, JsonElement>(call.Name, doc.RootElement.Clone()));
                    }
                }
                catch (JsonException)
                {
                    return null;
                }
            }
            return ret;
        }

        // Null when the calls are right, otherwise a word for the fault.
        internal static string? Fault(string category, JsonElement functions, IReadOnlyList<KeyValuePair<string, JsonElement>> calls, JsonElement answers)
        {
            ArgumentNullException.ThrowIfNull(category);
            ArgumentNullException.ThrowIfNull(calls);
            if (calls.Count != answers.GetArrayLength()) return "wrongCount";
            if (!category.Contains("parallel", StringComparison.Ordinal))
            {
                JsonElement function = category.Contains("multiple", StringComparison.Ordinal) ? Description(functions, answers[0]) : functions[0];
                return Call(function, calls[0], answers[0]);
            }
            HashSet<int> used = new HashSet<int>();
            foreach (JsonElement answer in answers.EnumerateArray())
            {
                JsonElement function = Description(functions, answer);
                string? fault = "wrongCount";
                for (int i = 0; i < calls.Count && fault != null; i++)
                {
                    if (used.Contains(i)) continue;
                    fault = Call(function, calls[i], answer);
                    if (fault == null) used.Add(i);
                }
                if (fault != null) return "noMatch";
            }
            return null;
        }

        private static JsonElement Description(JsonElement functions, JsonElement answer)
        {
            string name = answer.EnumerateObject().First().Name;
            return functions.EnumerateArray().First(f => f.GetProperty("name").ValueEquals(name));
        }

        private static string? Call(JsonElement function, KeyValuePair<string, JsonElement> call, JsonElement answer)
        {
            JsonElement possible = answer.EnumerateObject().First().Value;
            JsonElement parameters = function.GetProperty("parameters");
            JsonElement known = parameters.GetProperty("properties");
            if (!String.Equals(Name(function.GetProperty("name").GetString()!), call.Key, StringComparison.Ordinal)) return "wrongName";
            JsonElement ignored;
            if (parameters.GetProperty("required").EnumerateArray().Any(r => !call.Value.TryGetProperty(r.GetString()!, out ignored))) return "missingParameter";
            foreach (JsonProperty p in call.Value.EnumerateObject())
            {
                JsonElement detail;
                JsonElement accepted;
                if (!known.TryGetProperty(p.Name, out detail) || !possible.TryGetProperty(p.Name, out accepted)) return "unexpectedParameter";
                string described = detail.GetProperty("type").GetString()!;
                string expected = _Types[described];
                string? nested = described == "array" || described == "tuple" ? _Types[detail.GetProperty("items").GetProperty("type").GetString()!] : null;
                string? fault = Value(p.Value, List(accepted), expected, nested, described == "float" && TypeOf(p.Value) == _Integer);
                if (fault != null) return fault;
            }
            return possible.EnumerateObject().Any(p => !call.Value.TryGetProperty(p.Name, out ignored) && !Optional(p.Value)) ? "missingParameter" : null;
        }

        private static string? Value(JsonElement value, List<JsonElement> accepted, string expected, string? nested, bool asFloat)
        {
            bool variable;
            if (!HasType(value, asFloat ? _Float : TypeOf(value), accepted, expected, nested, out variable)) return "wrongType";
            bool right;
            if (variable) right = accepted.Any(a => Same(value, a));
            else if (expected == _Dictionary) right = Dictionary(value, accepted);
            else if (expected == _List && nested == _Dictionary) right = Dictionaries(value, accepted);
            else if (expected == _String) right = accepted.Any(a => a.ValueKind == JsonValueKind.String && Plain(a) == Plain(value));
            else if (expected == _List) right = accepted.Any(a => a.ValueKind == JsonValueKind.String ? Characters(value, a.GetString()!) : a.ValueKind == JsonValueKind.Array && SameItems(value, a));
            else right = accepted.Any(a => Same(value, a));
            return right ? null : "wrongValue";
        }

        // "variable" means that the answers have another type than the description, for example the name of a variable.
        private static bool HasType(JsonElement value, string type, List<JsonElement> accepted, string expected, string? nested, out bool variable)
        {
            string? answers = accepted.Where(a => a.ValueKind != JsonValueKind.String || a.GetString()!.Length > 0).Select(TypeOf).FirstOrDefault();
            variable = answers != null && answers != expected;
            if (type == expected)
            {
                if (nested == null) return true;
                bool ignored;
                foreach (JsonElement option in accepted)
                    if (option.ValueKind != JsonValueKind.Array || value.EnumerateArray().All(v => HasType(v, TypeOf(v), List(option), nested, null, out ignored))) return true;
                return false;
            }
            variable = true;
            return type == answers;
        }

        private static bool Dictionary(JsonElement value, List<JsonElement> accepted)
        {
            return accepted.Where(a => a.ValueKind == JsonValueKind.Object).Any(a => value.EnumerateObject().All(p =>
            {
                JsonElement options;
                return a.TryGetProperty(p.Name, out options) && options.ValueKind == JsonValueKind.Array && options.EnumerateArray().Any(o => SameText(p.Value, o));
            }) && a.EnumerateObject().All(o =>
            {
                JsonElement ignored;
                return value.TryGetProperty(o.Name, out ignored) || Optional(o.Value);
            }));
        }

        private static bool Dictionaries(JsonElement value, List<JsonElement> accepted)
        {
            // An empty text among the answers has the length 0, like an empty list.
            return accepted.Any(a => a.ValueKind == JsonValueKind.String ? value.GetArrayLength() == 0 && a.GetString()!.Length == 0
                : a.ValueKind == JsonValueKind.Array && a.GetArrayLength() == value.GetArrayLength()
                    && value.EnumerateArray().Zip(a.EnumerateArray()).All(p => p.First.ValueKind == JsonValueKind.Object && Dictionary(p.First, new List<JsonElement> { p.Second })));
        }

        private static bool Characters(JsonElement value, string text)
        {
            return value.GetArrayLength() == text.Length && value.EnumerateArray().Select((v, i) => v.ValueKind == JsonValueKind.String && Plain(v) == Plain(text[i].ToString())).All(s => s);
        }

        private static bool SameItems(JsonElement a, JsonElement b)
        {
            return a.GetArrayLength() == b.GetArrayLength() && a.EnumerateArray().Zip(b.EnumerateArray()).All(p => SameText(p.First, p.Second));
        }

        private static bool SameText(JsonElement a, JsonElement b)
        {
            return a.ValueKind == JsonValueKind.String && b.ValueKind == JsonValueKind.String ? Plain(a) == Plain(b) : Same(a, b);
        }

        // The operator == of Python, for which True, 1 and 1.0 are equal.
        private static bool Same(JsonElement a, JsonElement b)
        {
            if (IsNumber(a) && IsNumber(b))
            {
                BigInteger x;
                BigInteger y;
                if (Whole(a, out x) && Whole(b, out y)) return x == y;
                return Number(a) == Number(b);
            }
            if (a.ValueKind != b.ValueKind) return false;
            switch (a.ValueKind)
            {
                case JsonValueKind.String: return String.Equals(a.GetString(), b.GetString(), StringComparison.Ordinal);
                case JsonValueKind.Null: return true;
                case JsonValueKind.Array: return a.GetArrayLength() == b.GetArrayLength() && a.EnumerateArray().Zip(b.EnumerateArray()).All(p => Same(p.First, p.Second));
                case JsonValueKind.Object:
                    return a.EnumerateObject().Count() == b.EnumerateObject().Count() && a.EnumerateObject().All(p =>
                    {
                        JsonElement other;
                        return b.TryGetProperty(p.Name, out other) && Same(p.Value, other);
                    });
                default: return false;
            }
        }

        private static bool IsNumber(JsonElement value)
        {
            return value.ValueKind == JsonValueKind.Number || value.ValueKind == JsonValueKind.True || value.ValueKind == JsonValueKind.False;
        }

        private static bool Whole(JsonElement value, out BigInteger number)
        {
            number = value.ValueKind == JsonValueKind.True ? BigInteger.One : BigInteger.Zero;
            return value.ValueKind != JsonValueKind.Number || BigInteger.TryParse(value.GetRawText(), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out number);
        }

        private static double Number(JsonElement value)
        {
            return value.ValueKind == JsonValueKind.Number ? value.GetDouble() : value.ValueKind == JsonValueKind.True ? 1 : 0;
        }

        private static string TypeOf(JsonElement value)
        {
            switch (value.ValueKind)
            {
                case JsonValueKind.String: return _String;
                case JsonValueKind.Number: return value.GetRawText().AsSpan().IndexOfAny('.', 'e', 'E') < 0 ? _Integer : _Float;
                case JsonValueKind.True:
                case JsonValueKind.False: return "bool";
                case JsonValueKind.Array: return _List;
                case JsonValueKind.Object: return _Dictionary;
                default: return "NoneType";
            }
        }

        private static bool Optional(JsonElement options)
        {
            return options.ValueKind == JsonValueKind.String || (options.ValueKind == JsonValueKind.Array && options.EnumerateArray().Any(o => o.ValueKind == JsonValueKind.String && o.GetString()!.Length < 1));
        }

        private static List<JsonElement> List(JsonElement value)
        {
            return value.ValueKind == JsonValueKind.Array ? value.EnumerateArray().ToList() : new List<JsonElement>();
        }

        private static string Plain(JsonElement value)
        {
            return Plain(value.GetString()!);
        }

        private static string Plain(string text)
        {
            return _Ignored.Replace(text, "").ToLowerInvariant().Replace('\'', '"');
        }
    }
}
