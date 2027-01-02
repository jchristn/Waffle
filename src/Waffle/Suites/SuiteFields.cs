namespace Waffle.Suites
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text.Json;
    using System.Text.Json.Serialization.Metadata;
    using Waffle.Cases;
    using Waffle.Serialization;

    /// <summary>
    /// Finds fields of a suite file that the format does not have, fields given twice and required fields that are left out.
    /// Reading a file into a SuiteFile skips all of them silently, and the test would then not be the one the author wrote.
    /// schemas/waffle-suite-1.0.schema.json says the same. Thread safe (stateless).
    /// </summary>
    internal static class SuiteFields
    {
        /// <summary>
        /// Names the schema of the file for editors. The loader does not read it.
        /// </summary>
        internal const string SchemaField = "$schema";

        private const int _ListedNames = 20;

        private static readonly Dictionary<Type, string[]> _Required = new Dictionary<Type, string[]>
        {
            [typeof(SuiteFile)] = new string[] { "schemaVersion", "id", "version", "dimension", "templates" },
            [typeof(CaseTemplate)] = new string[] { "id", "subDimension", "kind", "requires" },
            [typeof(SuiteChanges)] = new string[] { "changes", "suite", "baseVersion", "templates" },
            [typeof(TemplateCase)] = new string[] { "id", "graders" },
            [typeof(TemplateSession)] = new string[] { "turns" },
            [typeof(ToolAction)] = new string[] { "tool" },
            [typeof(ToolRule)] = new string[] { "kind", "path", "message" },
            [typeof(TemplateTurn)] = new string[] { "user" },
            [typeof(TemplateBranch)] = new string[] { "id", "user" },
            [typeof(ToolCallPlan)] = new string[] { "name" },
            [typeof(ToolDefinition)] = new string[] { "name" },
            [typeof(ScriptedToolResult)] = new string[] { "tool", "result" },
            [typeof(GraderSpec)] = new string[] { "type", "checks" },
            [typeof(CheckSpec)] = new string[] { "id" },
            [typeof(SeededItem)] = new string[] { "id", "keywords" },
            [typeof(SeededLocation)] = new string[] { "file", "startLine" }
        };

        /// <summary>
        /// Problems in the text of a suite file that was read without an error, each with its JSON path.
        /// </summary>
        /// <param name="content">Text of the file. Not null.</param>
        /// <param name="changes">Whether it is a document with changes of a built-in suite and not a suite file.</param>
        /// <returns>Problems. Empty when there are none.</returns>
        internal static List<string> Check(string content, bool changes = false)
        {
            ArgumentNullException.ThrowIfNull(content);
            List<string> ret = new List<string>();
            using (JsonDocument doc = JsonText.Parse(content, new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip }))
            {
                Walk(doc.RootElement, changes ? WaffleJsonContext.Default.SuiteChanges : WaffleJsonContext.Default.SuiteFile, "$", ret);
            }
            return ret;
        }

        /// <summary>
        /// Fields of a part of a suite file.
        /// </summary>
        /// <param name="type">Type that holds the part. Not null.</param>
        /// <returns>Names in the order of the type.</returns>
        internal static List<string> Known(Type type)
        {
            ArgumentNullException.ThrowIfNull(type);
            JsonTypeInfo? info = WaffleJsonContext.Default.GetTypeInfo(type);
            List<string> ret = info == null ? new List<string>() : Settable(info).Select(p => p.Name).ToList();
            if (IsRoot(type)) ret.Insert(0, SchemaField);
            return ret;
        }

        /// <summary>
        /// Required fields of a part of a suite file.
        /// </summary>
        /// <param name="type">Type that holds the part. Not null.</param>
        /// <returns>Names.</returns>
        internal static IReadOnlyList<string> Required(Type type)
        {
            ArgumentNullException.ThrowIfNull(type);
            string[]? names;
            return _Required.TryGetValue(type, out names) ? names : Array.Empty<string>();
        }

        private static void Walk(JsonElement element, JsonTypeInfo? info, string path, List<string> problems)
        {
            if (info == null) return;
            if (info.Kind == JsonTypeInfoKind.Object && element.ValueKind == JsonValueKind.Object) Fields(element, info, path, problems);
            else if (info.Kind == JsonTypeInfoKind.Enumerable && element.ValueKind == JsonValueKind.Array)
            {
                JsonTypeInfo? item = Inner(info);
                int i = 0;
                foreach (JsonElement child in element.EnumerateArray()) Walk(child, item, path + "[" + (i++).ToString(CultureInfo.InvariantCulture) + "]", problems);
            }
            else if (info.Kind == JsonTypeInfoKind.Dictionary && element.ValueKind == JsonValueKind.Object)
            {
                JsonTypeInfo? value = Inner(info);
                HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
                foreach (JsonProperty p in element.EnumerateObject())
                {
                    string at = path + "." + Shorten(p.Name);
                    if (!seen.Add(p.Name)) problems.Add(at + " is given twice.");
                    Walk(p.Value, value, at, problems);
                }
            }
        }

        private static void Fields(JsonElement element, JsonTypeInfo info, string path, List<string> problems)
        {
            Dictionary<string, JsonPropertyInfo> fields = Settable(info).ToDictionary(p => p.Name, StringComparer.Ordinal);
            HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
            HashSet<string> given = new HashSet<string>(StringComparer.Ordinal);
            foreach (JsonProperty p in element.EnumerateObject())
            {
                string at = path + "." + Shorten(p.Name);
                if (!seen.Add(p.Name))
                {
                    problems.Add(at + " is given twice.");
                    continue;
                }
                if (IsRoot(info.Type) && p.Name == SchemaField) continue;
                JsonPropertyInfo? field;
                if (!fields.TryGetValue(p.Name, out field))
                {
                    problems.Add(at + " is not a known field" + Hint(p.Name, info.Type) + ".");
                    continue;
                }
                if (p.Value.ValueKind == JsonValueKind.Null) continue;
                given.Add(p.Name);
                Walk(p.Value, WaffleJsonContext.Default.GetTypeInfo(field.PropertyType), at, problems);
            }
            foreach (string name in Required(info.Type).Where(n => !given.Contains(n))) problems.Add(path + "." + name + " is required.");
        }

        private static string Hint(string name, Type type)
        {
            List<string> known = Known(type);
            string? nearest = NearestName.Find(name, known);
            if (nearest != null) return "; the nearest one is '" + nearest + "'";
            return known.Count > _ListedNames ? "; docs/CASE_FORMAT.md lists the fields" : "; the fields here are " + String.Join(", ", known);
        }

        private static IEnumerable<JsonPropertyInfo> Settable(JsonTypeInfo info)
        {
            return info.Kind == JsonTypeInfoKind.Object ? info.Properties.Where(p => p.Set != null) : Enumerable.Empty<JsonPropertyInfo>();
        }

        // Lists and maps of the format are List<T> and Dictionary<string, T>: the last argument is what they hold.
        private static JsonTypeInfo? Inner(JsonTypeInfo info)
        {
            Type[] arguments = info.Type.GetGenericArguments();
            return arguments.Length < 1 ? null : WaffleJsonContext.Default.GetTypeInfo(arguments[arguments.Length - 1]);
        }

        private static bool IsRoot(Type type)
        {
            return type == typeof(SuiteFile) || type == typeof(SuiteChanges);
        }

        private static string Shorten(string name)
        {
            return name.Length <= 80 ? name : name.Substring(0, 80) + "...";
        }
    }
}
