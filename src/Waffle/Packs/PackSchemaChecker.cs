namespace Waffle.Packs
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.Json;
    using System.Text.RegularExpressions;

    /// <summary>
    /// Checks that a JSON Schema uses only what Waffle's validator supports. A keyword that would be ignored is a problem,
    /// because the author would believe it was enforced. Thread safe (stateless).
    /// </summary>
    internal static class PackSchemaChecker
    {
        private static readonly string[] _Notes = new string[] { "$schema", "$id", "$comment", "title", "description", "examples", "default" };
        private static readonly string[] _Types = new string[] { "object", "array", "string", "number", "integer", "boolean", "null" };

        internal static void Check(JsonElement schema, string path, List<PackProblem> problems)
        {
            ArgumentNullException.ThrowIfNull(path);
            ArgumentNullException.ThrowIfNull(problems);
            if (schema.ValueKind != JsonValueKind.Object)
            {
                Add(problems, path, PackProblemCodes.AnswerFormInvalid, "must be a JSON Schema object");
                return;
            }
            foreach (JsonProperty p in schema.EnumerateObject())
            {
                string at = path + "." + p.Name;
                JsonElement v = p.Value;
                switch (p.Name)
                {
                    case "type":
                        List<JsonElement> types = v.ValueKind == JsonValueKind.Array ? v.EnumerateArray().ToList() : new List<JsonElement> { v };
                        if (types.Count < 1 || types.Any(t => t.ValueKind != JsonValueKind.String || !_Types.Contains(t.GetString()))) Add(problems, at, PackProblemCodes.AnswerFormInvalid, "must be one or more of " + String.Join(", ", _Types));
                        break;
                    case "enum":
                        if (v.ValueKind != JsonValueKind.Array || v.GetArrayLength() < 1) Add(problems, at, PackProblemCodes.AnswerFormInvalid, "must be a list with at least one value");
                        break;
                    case "const":
                        break;
                    case "properties":
                        if (v.ValueKind != JsonValueKind.Object) Add(problems, at, PackProblemCodes.AnswerFormInvalid, "must be an object");
                        else foreach (JsonProperty child in v.EnumerateObject()) Check(child.Value, at + "." + child.Name, problems);
                        break;
                    case "required":
                        if (v.ValueKind != JsonValueKind.Array || v.EnumerateArray().Any(e => e.ValueKind != JsonValueKind.String)) Add(problems, at, PackProblemCodes.AnswerFormInvalid, "must be a list of names");
                        break;
                    case "additionalProperties":
                        if (v.ValueKind == JsonValueKind.Object) Check(v, at, problems);
                        else if (v.ValueKind != JsonValueKind.True && v.ValueKind != JsonValueKind.False) Add(problems, at, PackProblemCodes.AnswerFormInvalid, "must be true, false or a schema");
                        break;
                    case "items":
                        Check(v, at, problems);
                        break;
                    case "minItems":
                    case "maxItems":
                    case "minLength":
                    case "maxLength":
                        int whole;
                        if (v.ValueKind != JsonValueKind.Number || !v.TryGetInt32(out whole) || whole < 0) Add(problems, at, PackProblemCodes.AnswerFormInvalid, "must be a whole number of 0 or more");
                        break;
                    case "minimum":
                    case "maximum":
                        if (v.ValueKind != JsonValueKind.Number) Add(problems, at, PackProblemCodes.AnswerFormInvalid, "must be a number");
                        break;
                    case "pattern":
                        if (v.ValueKind != JsonValueKind.String || !Compiles(v.GetString()!)) Add(problems, at, PackProblemCodes.AnswerFormInvalid, "must be a regular expression");
                        break;
                    default:
                        if (!_Notes.Contains(p.Name)) Add(problems, at, PackProblemCodes.AnswerKeywordUnknown, "is a JSON Schema keyword that Waffle does not support", "value", p.Name);
                        break;
                }
            }
        }

        private static bool Compiles(string pattern)
        {
            try
            {
                Regex unused = new Regex(pattern, RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));
                return true;
            }
            catch (ArgumentException)
            {
                return false;
            }
        }

        private static void Add(List<PackProblem> problems, string path, string code, string message, params string[] parameters)
        {
            problems.Add(PackProblem.Of(path, code, message, parameters));
        }
    }
}
