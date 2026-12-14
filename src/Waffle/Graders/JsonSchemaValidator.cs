namespace Waffle.Graders
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text.Json;
    using System.Text.RegularExpressions;

    /// <summary>
    /// A small JSON schema validator for the subset Waffle cases use: type (or a list of types), properties,
    /// required, enum, const, items, minItems, maxItems, additionalProperties (false or a schema), minimum,
    /// maximum, minLength, maxLength and pattern. Thread safe (stateless).
    /// </summary>
    public static class JsonSchemaValidator
    {
        /// <summary>
        /// Validate an instance against a schema.
        /// </summary>
        /// <param name="schema">Schema element.</param>
        /// <param name="instance">Instance element.</param>
        /// <returns>Violations, empty when valid.</returns>
        public static List<SchemaViolation> Validate(JsonElement schema, JsonElement instance)
        {
            List<SchemaViolation> ret = new List<SchemaViolation>();
            Walk(schema, instance, "$", ret);
            return ret;
        }

        private static void Walk(JsonElement schema, JsonElement inst, string path, List<SchemaViolation> v)
        {
            if (schema.ValueKind != JsonValueKind.Object) return;
            JsonElement el;
            if (schema.TryGetProperty("type", out el))
            {
                List<string> types = el.ValueKind == JsonValueKind.Array ? el.EnumerateArray().Select(e => e.GetString() ?? "").ToList() : new List<string> { el.GetString() ?? "" };
                if (!types.Any(t => IsType(inst, t)))
                {
                    v.Add(new SchemaViolation { Category = "types", Path = path, Message = "expected " + String.Join(" or ", types) + ", got " + Kind(inst) });
                    return;
                }
            }
            if (schema.TryGetProperty("enum", out el) && el.ValueKind == JsonValueKind.Array)
            {
                if (!el.EnumerateArray().Any(e => JsonEquals(e, inst))) v.Add(new SchemaViolation { Category = "enum", Path = path, Message = Raw(inst) + " is not one of " + String.Join(", ", el.EnumerateArray().Select(Raw)) });
            }
            if (schema.TryGetProperty("const", out el) && !JsonEquals(el, inst)) v.Add(new SchemaViolation { Category = "enum", Path = path, Message = Raw(inst) + " is not " + Raw(el) });

            if (inst.ValueKind == JsonValueKind.Object)
            {
                HashSet<string> declared = new HashSet<string>(StringComparer.Ordinal);
                if (schema.TryGetProperty("properties", out el) && el.ValueKind == JsonValueKind.Object)
                {
                    foreach (JsonProperty p in el.EnumerateObject())
                    {
                        declared.Add(p.Name);
                        JsonElement child;
                        if (inst.TryGetProperty(p.Name, out child)) Walk(p.Value, child, path + "." + p.Name, v);
                    }
                }
                if (schema.TryGetProperty("required", out el) && el.ValueKind == JsonValueKind.Array)
                {
                    foreach (JsonElement r in el.EnumerateArray())
                    {
                        string name = r.GetString() ?? "";
                        JsonElement tmp;
                        if (!inst.TryGetProperty(name, out tmp)) v.Add(new SchemaViolation { Category = "required", Path = path, Message = "missing required field " + name });
                    }
                }
                if (schema.TryGetProperty("additionalProperties", out el))
                {
                    foreach (JsonProperty p in inst.EnumerateObject())
                    {
                        if (declared.Contains(p.Name)) continue;
                        if (el.ValueKind == JsonValueKind.False) v.Add(new SchemaViolation { Category = "additionalProperties", Path = path + "." + p.Name, Message = "unexpected field " + p.Name });
                        else if (el.ValueKind == JsonValueKind.Object) Walk(el, p.Value, path + "." + p.Name, v);
                    }
                }
            }
            if (inst.ValueKind == JsonValueKind.Array)
            {
                int count = inst.GetArrayLength();
                if (schema.TryGetProperty("minItems", out el) && el.ValueKind == JsonValueKind.Number && count < el.GetInt32()) v.Add(new SchemaViolation { Category = "bounds", Path = path, Message = count + " items, minimum " + el.GetInt32() });
                if (schema.TryGetProperty("maxItems", out el) && el.ValueKind == JsonValueKind.Number && count > el.GetInt32()) v.Add(new SchemaViolation { Category = "bounds", Path = path, Message = count + " items, maximum " + el.GetInt32() });
                if (schema.TryGetProperty("items", out el) && el.ValueKind == JsonValueKind.Object)
                {
                    int i = 0;
                    foreach (JsonElement item in inst.EnumerateArray()) { Walk(el, item, path + "[" + i + "]", v); i++; }
                }
            }
            if (inst.ValueKind == JsonValueKind.Number)
            {
                double d = inst.GetDouble();
                if (schema.TryGetProperty("minimum", out el) && el.ValueKind == JsonValueKind.Number && d < el.GetDouble()) v.Add(new SchemaViolation { Category = "bounds", Path = path, Message = Raw(inst) + " below minimum " + Raw(el) });
                if (schema.TryGetProperty("maximum", out el) && el.ValueKind == JsonValueKind.Number && d > el.GetDouble()) v.Add(new SchemaViolation { Category = "bounds", Path = path, Message = Raw(inst) + " above maximum " + Raw(el) });
            }
            if (inst.ValueKind == JsonValueKind.String)
            {
                string s = inst.GetString() ?? "";
                if (schema.TryGetProperty("minLength", out el) && el.ValueKind == JsonValueKind.Number && s.Length < el.GetInt32()) v.Add(new SchemaViolation { Category = "bounds", Path = path, Message = "string shorter than " + el.GetInt32() });
                if (schema.TryGetProperty("maxLength", out el) && el.ValueKind == JsonValueKind.Number && s.Length > el.GetInt32()) v.Add(new SchemaViolation { Category = "bounds", Path = path, Message = "string longer than " + el.GetInt32() });
                if (schema.TryGetProperty("pattern", out el) && el.ValueKind == JsonValueKind.String && !Regex.IsMatch(s, el.GetString() ?? "", RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1)))
                    v.Add(new SchemaViolation { Category = "bounds", Path = path, Message = "\"" + s + "\" does not match " + el.GetString() });
            }
        }

        private static bool IsType(JsonElement e, string type)
        {
            switch (type)
            {
                case "object": return e.ValueKind == JsonValueKind.Object;
                case "array": return e.ValueKind == JsonValueKind.Array;
                case "string": return e.ValueKind == JsonValueKind.String;
                case "number": return e.ValueKind == JsonValueKind.Number;
                case "integer":
                    {
                        if (e.ValueKind != JsonValueKind.Number) return false;
                        double d = e.GetDouble();
                        return Math.Abs(d - Math.Round(d)) < 1e-12;
                    }
                case "boolean": return e.ValueKind == JsonValueKind.True || e.ValueKind == JsonValueKind.False;
                case "null": return e.ValueKind == JsonValueKind.Null;
                default: return true;
            }
        }

        private static string Kind(JsonElement e)
        {
            switch (e.ValueKind)
            {
                case JsonValueKind.Object: return "object";
                case JsonValueKind.Array: return "array";
                case JsonValueKind.String: return "string";
                case JsonValueKind.Number: return "number";
                case JsonValueKind.True:
                case JsonValueKind.False: return "boolean";
                case JsonValueKind.Null: return "null";
                default: return "undefined";
            }
        }

        private static bool JsonEquals(JsonElement a, JsonElement b)
        {
            if (a.ValueKind == JsonValueKind.Number && b.ValueKind == JsonValueKind.Number) return Math.Abs(a.GetDouble() - b.GetDouble()) < 1e-12;
            if (a.ValueKind != b.ValueKind) return false;
            if (a.ValueKind == JsonValueKind.String) return String.Equals(a.GetString(), b.GetString(), StringComparison.Ordinal);
            return String.Equals(a.GetRawText(), b.GetRawText(), StringComparison.Ordinal);
        }

        private static string Raw(JsonElement e)
        {
            string s = e.GetRawText();
            return s.Length > 40 ? s.Substring(0, 37) + "..." : s;
        }
    }
}
