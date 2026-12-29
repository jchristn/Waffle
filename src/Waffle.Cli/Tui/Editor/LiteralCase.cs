namespace Waffle.Cli.Tui.Editor
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Text;
    using System.Text.Encodings.Web;
    using System.Text.Json;
    using System.Text.Json.Nodes;
    using Waffle.Cases;
    using Waffle.Serialization;
    using Waffle.Suites;

    /// <summary>
    /// Writes one generated case out as a literal template: its system prompt, turns, tools, checks and reference, with
    /// every value fixed. Used to start a template from a built-in generated case, since most generators build only
    /// their own templates.
    /// </summary>
    public static class LiteralCase
    {
        /// <summary>
        /// The parameter that stands for a literal <c>{{</c> in case text, so it is not read as a placeholder.
        /// </summary>
        public const string OpenBracesParameter = "open_braces";

        /// <summary>
        /// Why a case cannot be a literal template, or null when it can.
        /// </summary>
        /// <param name="c">Case. Not null.</param>
        /// <returns>Reason or null.</returns>
        /// <exception cref="ArgumentNullException">Case is null.</exception>
        public static string? Problem(CaseInstance c)
        {
            ArgumentNullException.ThrowIfNull(c);
            if (c.Sessions.Count < 1 || c.Sessions.Any(x => x.Turns.Count < 1)) return "the case has no turns";
            return null;
        }

        /// <summary>
        /// The literal template text of a case.
        /// </summary>
        /// <param name="c">Case. Not null.</param>
        /// <param name="id">New template id. Not null or empty.</param>
        /// <param name="description">Description, or null.</param>
        /// <returns>Template text (one JSON object, two-space indentation).</returns>
        /// <exception cref="ArgumentNullException">Case or id is null.</exception>
        /// <exception cref="InvalidOperationException">The case cannot be a literal template (see <see cref="Problem"/>).</exception>
        public static string ToTemplateText(CaseInstance c, string id, string? description)
        {
            ArgumentNullException.ThrowIfNull(c);
            if (String.IsNullOrWhiteSpace(id)) throw new ArgumentNullException(nameof(id));
            string? problem = Problem(c);
            if (problem != null) throw new InvalidOperationException("This case cannot be written as a literal template: " + problem + ".");
            TemplateCase own = TemplateCase.From(c, "copy", null);

            CaseTemplate t = new CaseTemplate
            {
                Id = id, SubDimension = c.SubDimension, Kind = c.Kind.ToString().ToLowerInvariant(), Requires = c.Requires.Select(Requirement).ToList(), Description = description,
                System = own.System, Prompt = own.Prompt, Turns = own.Turns, Sessions = own.Sessions, Tools = own.Tools, ToolIterations = own.ToolIterations,
                Graders = own.Graders, Reference = own.Reference, ReferenceToolCalls = own.ReferenceToolCalls, Hints = own.Hints
            };

            JsonNode? node = JsonSerializer.SerializeToNode(t, WaffleJsonContext.Default.CaseTemplate);
            if (node is not JsonObject root) throw new InvalidOperationException("The case could not be written as JSON.");
            Prune(root, false);
            if (ProtectBraces(root))
            {
                JsonObject parameters = new JsonObject();
                parameters[OpenBracesParameter] = new JsonObject { ["pick"] = new JsonArray(JsonValue.Create("{{")) };
                root["parameters"] = parameters;
            }
            return Write(root);
        }

        private static string Requirement(RequirementEnum r)
        {
            string name = r.ToString();
            return Char.ToLowerInvariant(name[0]) + name.Substring(1);
        }

        // An empty list of a check says something: with no allowed paths, no file may change.
        private static void Prune(JsonNode? node, bool inCheck)
        {
            if (node is JsonObject obj)
            {
                foreach (string key in obj.Select(p => p.Key).ToList())
                {
                    JsonNode? value = obj[key];
                    Prune(value, inCheck || key == "checks");
                    bool empty = value == null
                        || (value is JsonArray a && a.Count == 0 && !inCheck)
                        || (value is JsonObject o && o.Count == 0)
                        || (key == "required" && value is JsonValue rv && rv.TryGetValue<bool>(out bool required) && required)
                        || (key == "session" && value is JsonValue sv && sv.TryGetValue<int>(out int sessionIndex) && sessionIndex == 0);
                    if (empty) obj.Remove(key);
                }
            }
            else if (node is JsonArray array)
            {
                foreach (JsonNode? item in array) Prune(item, inCheck);
            }
        }

        private static bool ProtectBraces(JsonNode? node)
        {
            bool found = false;
            if (node is JsonObject obj)
            {
                foreach (string key in obj.Select(p => p.Key).ToList())
                {
                    JsonNode? value = obj[key];
                    if (value is JsonValue v && v.TryGetValue<string>(out string? s) && s != null && s.Contains("{{", StringComparison.Ordinal))
                    {
                        obj[key] = JsonValue.Create(s.Replace("{{", "{{" + OpenBracesParameter + "}}", StringComparison.Ordinal));
                        found = true;
                    }
                    else if (ProtectBraces(value))
                    {
                        found = true;
                    }
                }
            }
            else if (node is JsonArray array)
            {
                for (int i = 0; i < array.Count; i++)
                {
                    JsonNode? value = array[i];
                    if (value is JsonValue v && v.TryGetValue<string>(out string? s) && s != null && s.Contains("{{", StringComparison.Ordinal))
                    {
                        array[i] = JsonValue.Create(s.Replace("{{", "{{" + OpenBracesParameter + "}}", StringComparison.Ordinal));
                        found = true;
                    }
                    else if (ProtectBraces(value))
                    {
                        found = true;
                    }
                }
            }
            return found;
        }

        private static string Write(JsonNode node)
        {
            using (MemoryStream stream = new MemoryStream())
            {
                using (Utf8JsonWriter writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping }))
                {
                    node.WriteTo(writer);
                }
                return Encoding.UTF8.GetString(stream.ToArray());
            }
        }
    }
}
