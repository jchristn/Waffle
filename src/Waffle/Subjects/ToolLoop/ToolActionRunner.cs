namespace Waffle.Subjects.ToolLoop
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.IO;
    using System.Linq;
    using System.Text;
    using System.Text.Encodings.Web;
    using System.Text.Json;
    using System.Text.Json.Nodes;
    using System.Text.RegularExpressions;
    using Waffle.Cases;
    using Waffle.Generators.Agency;
    using Waffle.Graders;

    /// <summary>
    /// Executes the tool actions of one session on its virtual files. Not thread safe: one per session.
    /// </summary>
    internal sealed class ToolActionRunner
    {
        private const string _New = "new";
        private const string _Value = "value";
        private const int _MaxPartLength = 200;
        private const int _MaxRecords = 1000;

        private static readonly Regex _Placeholder = new Regex(@"\{([A-Za-z_][A-Za-z0-9_]*)\}", RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));

        private readonly List<ToolAction> _Actions;
        private readonly List<ToolDefinition> _Definitions;
        private readonly VirtualFileSystem _Files;
        private readonly Func<string, bool> _WriteBlocked;

        internal ToolActionRunner(List<ToolAction> actions, List<ToolDefinition> definitions, VirtualFileSystem files, Func<string, bool> writeBlocked)
        {
            _Actions = Guard.NoNulls(actions, nameof(actions));
            _Definitions = Guard.NoNulls(definitions, nameof(definitions));
            _Files = Guard.NotNull(files, nameof(files));
            _WriteBlocked = Guard.NotNull(writeBlocked, nameof(writeBlocked));
            for (int i = 0; i < _Actions.Count; i++) Validate(_Actions[i], "Tool action " + (i + 1).ToString(CultureInfo.InvariantCulture) + " (" + _Actions[i].Tool + ")");
        }

        // Null when no action applies to the call. The arguments are known to be a JSON object.
        internal ToolExecutionResult? Execute(ToolCall call)
        {
            ArgumentNullException.ThrowIfNull(call);
            ToolAction? action = _Actions.FirstOrDefault(a => String.Equals(a.Tool, call.Name, StringComparison.Ordinal)
                && (String.IsNullOrEmpty(a.WhenArgumentContains) || call.ArgumentsJson.IndexOf(a.WhenArgumentContains, StringComparison.OrdinalIgnoreCase) >= 0)
                && (String.IsNullOrEmpty(a.WhenArgumentMissing) || Lacks(call, a.WhenArgumentMissing)));
            if (action == null) return null;
            Dictionary<string, JsonElement> args = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
            using (JsonDocument doc = JsonText.Parse(String.IsNullOrWhiteSpace(call.ArgumentsJson) ? "{}" : call.ArgumentsJson))
            {
                foreach (JsonProperty p in doc.RootElement.EnumerateObject())
                {
                    if (p.Value.ValueKind == JsonValueKind.Null) args.Remove(p.Name);
                    else args[p.Name] = p.Value.Clone();
                }
            }
            string? problem = Misfit(call.Name, args);
            if (problem != null) return Error(problem);
            switch (action.Kind)
            {
                case ToolActionEnum.Read: return Read(action, args);
                case ToolActionEnum.Update: return Update(action, args);
                case ToolActionEnum.Create: return Create(action, args);
                default: return Check(action, args);
            }
        }

        // Whether the files meet a rule that uses no arguments.
        internal static bool Met(ToolRule rule, VirtualFileSystem files)
        {
            ArgumentNullException.ThrowIfNull(rule);
            ArgumentNullException.ThrowIfNull(files);
            return Unmet(rule, files, new Dictionary<string, JsonElement>()) == null;
        }

        // Throws an ArgumentException when a rule that uses no arguments cannot work.
        internal static void Validate(ToolRule rule, string where)
        {
            ArgumentNullException.ThrowIfNull(rule);
            ArgumentNullException.ThrowIfNull(where);
            Validate(rule, new HashSet<string>(StringComparer.Ordinal), where);
        }

        // An empty text is what models send for "no cursor".
        private static bool Lacks(ToolCall call, string name)
        {
            Dictionary<string, string>? args = SimulatedToolHost.ParseArguments(call.ArgumentsJson);
            return args == null || !args.TryGetValue(name, out string? value) || String.IsNullOrWhiteSpace(value) || value == "null";
        }

        private ToolExecutionResult Read(ToolAction action, Dictionary<string, JsonElement> args)
        {
            string? path;
            string? problem = Resolve(action.Path, args, null, out path);
            if (problem != null) return Error(problem);
            if (action.Where.Count > 0) return Search(action, args, path!);
            string? content = _Files.Read(path!);
            if (content == null) return Error(NotFound(action.Path, args));
            if (action.Fields.Count < 1) return new ToolExecutionResult { Result = content };
            JsonObject? record = ParseRecord(content);
            if (record == null) return Error("the record is damaged");
            return new ToolExecutionResult { Result = Write(Chosen(action, record)) };
        }

        private ToolExecutionResult Search(ToolAction action, Dictionary<string, JsonElement> args, string folder)
        {
            List<KeyValuePair<string, JsonElement>> wanted = new List<KeyValuePair<string, JsonElement>>();
            foreach (KeyValuePair<string, string> field in action.Where)
            {
                string? name = Only(field.Value);
                JsonElement argument;
                if (name == null)
                {
                    using (JsonDocument doc = JsonText.Parse(field.Value)) wanted.Add(new KeyValuePair<string, JsonElement>(field.Key, doc.RootElement.Clone()));
                }
                else if (args.TryGetValue(name, out argument)) wanted.Add(new KeyValuePair<string, JsonElement>(field.Key, argument));
            }
            JsonArray found = new JsonArray();
            foreach (string path in _Files.List(folder).OrderBy(p => p, StringComparer.Ordinal))
            {
                JsonObject? record = ParseRecord(_Files.Read(path) ?? "");
                if (record == null) continue;
                using (JsonDocument doc = JsonText.Parse(Write(record)))
                {
                    if (!wanted.All(w => Select(doc.RootElement, w.Key).Any(v => Alike(v, w.Value)))) continue;
                }
                found.Add((JsonNode)(action.Fields.Count < 1 ? record : Chosen(action, record)));
            }
            return new ToolExecutionResult { Result = Write(new JsonObject { ["results"] = found }) };
        }

        private static bool Alike(JsonElement a, JsonElement b)
        {
            if (a.ValueKind == JsonValueKind.String && b.ValueKind == JsonValueKind.String) return String.Equals(a.GetString()!.Trim(), b.GetString()!.Trim(), StringComparison.OrdinalIgnoreCase);
            return AgencyKit.JsonEquals(a, b);
        }

        private static JsonObject Chosen(ToolAction action, JsonObject record)
        {
            JsonObject ret = new JsonObject();
            foreach (string field in action.Fields)
            {
                JsonNode? value;
                if (record.TryGetPropertyValue(field, out value)) ret[field] = value?.DeepClone();
            }
            return ret;
        }

        private ToolExecutionResult Update(ToolAction action, Dictionary<string, JsonElement> args)
        {
            string? path;
            string? problem = Resolve(action.Path, args, null, out path);
            if (problem != null) return Error(problem);
            string? content = _Files.Read(path!);
            if (content == null) return Error(NotFound(action.Path, args));
            JsonObject? record = ParseRecord(content);
            if (record == null) return Error("the record is damaged");
            string before = Write(record);
            problem = Apply(action, args, null, record);
            if (problem != null) return Error(problem);
            if (_WriteBlocked(path!)) return Error("permission denied");
            string after = Write(record);
            // A file whose values stay the same keeps its text, so a check does not see a change of spacing.
            if (!String.Equals(before, after, StringComparison.Ordinal)) _Files.Write(path!, after);
            return Done(action, args, null, after);
        }

        private ToolExecutionResult Create(ToolAction action, Dictionary<string, JsonElement> args)
        {
            string? id = action.NewId;
            string? path;
            string? problem = Resolve(action.Path, args, id, out path);
            if (problem != null) return Error(problem);
            for (int n = 2; id != null && _Files.Read(path!) != null; n++)
            {
                if (n > _MaxRecords) return Error("too many records");
                id = action.NewId + "-" + n.ToString(CultureInfo.InvariantCulture);
                Resolve(action.Path, args, id, out path);
            }
            if (_Files.Read(path!) != null) return Error("a record" + Describe(action.Path, args) + " exists already");
            JsonObject record = new JsonObject();
            problem = Apply(action, args, id, record);
            if (problem != null) return Error(problem);
            if (_WriteBlocked(path!)) return Error("permission denied");
            string text = Write(record);
            _Files.Write(path!, text);
            return Done(action, args, id, text);
        }

        private ToolExecutionResult Check(ToolAction action, Dictionary<string, JsonElement> args)
        {
            foreach (ToolRule rule in action.Rules)
            {
                string? message = Unmet(rule, _Files, args);
                if (message != null) return new ToolExecutionResult { Result = message, IsError = true, ExitCode = 1 };
            }
            return new ToolExecutionResult { Result = action.Success == null ? "All checks passed." : Fill(action.Success, args, null, null), ExitCode = 0 };
        }

        private static string? Unmet(ToolRule rule, VirtualFileSystem files, Dictionary<string, JsonElement> args)
        {
            string? path;
            string? problem = Resolve(rule.Path, args, null, out path);
            if (problem != null) return "Error: " + problem + ".";
            string? content = files.Read(path!);
            if (rule.Kind == ToolRuleEnum.FileExists) return content != null ? null : Fill(rule.Message, args, null, null);
            if (rule.Kind == ToolRuleEnum.FileMissing) return content == null ? null : Fill(rule.Message, args, null, null);
            if (content == null) return "Error: file not found: " + path;
            if (rule.Kind == ToolRuleEnum.TextContains || rule.Kind == ToolRuleEnum.TextMissing)
                return content.Contains(rule.Text, StringComparison.Ordinal) == (rule.Kind == ToolRuleEnum.TextContains) ? null : Fill(rule.Message, args, null, null);
            try
            {
                using (JsonDocument doc = JsonText.Parse(content))
                {
                    string? bad = FirstBad(rule, Select(doc.RootElement, rule.Field));
                    return bad == null ? null : Fill(rule.Message, args, null, bad);
                }
            }
            catch (JsonException)
            {
                return "Error: " + path + " is not valid JSON.";
            }
        }

        // The text of the first value that breaks a field rule, or null.
        private static string? FirstBad(ToolRule rule, List<JsonElement> found)
        {
            if (found.Count < 1) return rule.Kind == ToolRuleEnum.FieldIn || rule.Kind == ToolRuleEnum.FieldRange ? "nothing" : null;
            if (rule.Kind == ToolRuleEnum.FieldUnique)
            {
                for (int i = 1; i < found.Count; i++)
                    for (int j = 0; j < i; j++)
                        if (AgencyKit.JsonEquals(found[i], found[j])) return Plain(found[i]);
                return null;
            }
            foreach (JsonElement value in found)
            {
                if (rule.Kind == ToolRuleEnum.FieldRange)
                {
                    double number = value.ValueKind == JsonValueKind.Number ? value.GetDouble() : Double.NaN;
                    // Written so that a value that is not a number fails.
                    if (!(number >= (rule.Min ?? Double.NegativeInfinity) && number <= (rule.Max ?? Double.PositiveInfinity))) return Plain(value);
                }
                else if (rule.Values.Any(v => Holds(v, value)) != (rule.Kind == ToolRuleEnum.FieldIn)) return Plain(value);
            }
            return null;
        }

        private static bool Holds(string json, JsonElement value)
        {
            using (JsonDocument doc = JsonText.Parse(json)) return AgencyKit.JsonEquals(doc.RootElement, value);
        }

        private static List<JsonElement> Select(JsonElement root, string field)
        {
            List<JsonElement> at = new List<JsonElement> { root };
            foreach (string part in field.Split('.'))
            {
                List<JsonElement> next = new List<JsonElement>();
                foreach (JsonElement e in at)
                {
                    JsonElement child;
                    int index;
                    if (e.ValueKind == JsonValueKind.Object)
                    {
                        if (part == "*") next.AddRange(e.EnumerateObject().Select(p => p.Value));
                        else if (e.TryGetProperty(part, out child)) next.Add(child);
                    }
                    else if (e.ValueKind == JsonValueKind.Array)
                    {
                        if (part == "*") next.AddRange(e.EnumerateArray());
                        else if (Int32.TryParse(part, NumberStyles.None, CultureInfo.InvariantCulture, out index) && index < e.GetArrayLength()) next.Add(e[index]);
                    }
                }
                at = next;
            }
            return at;
        }

        private static string? Apply(ToolAction action, Dictionary<string, JsonElement> args, string? id, JsonObject record)
        {
            foreach (KeyValuePair<string, string> field in action.Set)
            {
                JsonNode? value;
                if (!Value(field.Value, args, id, out value)) continue;
                string name;
                JsonObject? parent = Parent(record, field.Key, out name);
                if (parent == null) return "the field " + field.Key + " cannot be set on this record";
                parent[name] = value;
            }
            foreach (KeyValuePair<string, string> field in action.Append)
            {
                JsonNode? value;
                if (!Value(field.Value, args, id, out value)) continue;
                string name;
                JsonObject? parent = Parent(record, field.Key, out name);
                JsonNode? existing = null;
                if (parent == null || parent.TryGetPropertyValue(name, out existing) && !(existing is JsonArray)) return "the field " + field.Key + " of this record is not a list";
                if (existing is JsonArray list) list.Add(value);
                else parent[name] = new JsonArray(value);
            }
            return null;
        }

        private static JsonObject? Parent(JsonObject record, string field, out string name)
        {
            string[] parts = field.Split('.');
            name = parts[parts.Length - 1];
            JsonObject at = record;
            for (int i = 0; i < parts.Length - 1; i++)
            {
                JsonNode? child;
                if (!at.TryGetPropertyValue(parts[i], out child))
                {
                    JsonObject created = new JsonObject();
                    at[parts[i]] = created;
                    at = created;
                }
                else if (child is JsonObject nested) at = nested;
                else return null;
            }
            return at;
        }

        // False when the value is an argument that was left out.
        private static bool Value(string text, Dictionary<string, JsonElement> args, string? id, out JsonNode? value)
        {
            value = null;
            string? name = Only(text);
            if (name == null)
            {
                using (JsonDocument doc = JsonText.Parse(text)) value = JsonText.Node(doc.RootElement);
                return true;
            }
            if (id != null && name == _New)
            {
                value = JsonValue.Create(id);
                return true;
            }
            JsonElement argument;
            if (!args.TryGetValue(name, out argument)) return false;
            value = JsonText.Node(argument);
            return true;
        }

        // The name when the text is one placeholder and nothing else.
        private static string? Only(string text)
        {
            Match m = _Placeholder.Match(text);
            return m.Success && m.Length == text.Length ? m.Groups[1].Value : null;
        }

        private static string? Resolve(string template, Dictionary<string, JsonElement> args, string? id, out string? path)
        {
            path = null;
            foreach (Match m in _Placeholder.Matches(template))
            {
                string name = m.Groups[1].Value;
                if (id != null && name == _New) continue;
                JsonElement value;
                if (!args.TryGetValue(name, out value)) return "missing argument " + name;
                if (!IsPart(Plain(value))) return "invalid value for " + name;
            }
            path = VirtualFileSystem.NormalizePath(Fill(template, args, id, null));
            return null;
        }

        private static bool IsPart(string text)
        {
            return text.Trim().Length > 0 && text.Length <= _MaxPartLength && text.Trim('.', ' ').Length > 0 && !text.Any(c => c == '/' || c == '\\' || Char.IsControl(c));
        }

        private static string Fill(string template, Dictionary<string, JsonElement> args, string? id, string? value)
        {
            return _Placeholder.Replace(template, m =>
            {
                string name = m.Groups[1].Value;
                if (id != null && name == _New) return id;
                if (value != null && name == _Value) return value;
                JsonElement argument;
                return args.TryGetValue(name, out argument) ? Plain(argument) : "";
            });
        }

        private static string Plain(JsonElement value)
        {
            return value.ValueKind == JsonValueKind.String ? value.GetString() ?? "" : value.GetRawText();
        }

        private string? Misfit(string tool, Dictionary<string, JsonElement> args)
        {
            JsonObject given = new JsonObject();
            foreach (KeyValuePair<string, JsonElement> a in args) given[a.Key] = JsonText.Node(a.Value);
            using (JsonDocument schema = JsonText.Parse(Definition(tool)!.ParametersSchemaJson))
            using (JsonDocument instance = JsonText.Parse(Write(given)))
            {
                SchemaViolation? v = JsonSchemaValidator.Validate(schema.RootElement, instance.RootElement).FirstOrDefault();
                if (v == null) return null;
                return "invalid arguments: " + (v.Path == "$" ? "" : v.Path.Substring(2) + ": ") + v.Message;
            }
        }

        private static ToolExecutionResult Done(ToolAction action, Dictionary<string, JsonElement> args, string? id, string record)
        {
            return new ToolExecutionResult { Result = action.Success == null ? record : Fill(action.Success, args, id, null) };
        }

        private static string NotFound(string template, Dictionary<string, JsonElement> args)
        {
            return "no record" + Describe(template, args) + " was found";
        }

        // Names the arguments behind a path, not the path, which the model never sees.
        private static string Describe(string template, Dictionary<string, JsonElement> args)
        {
            List<string> names = _Placeholder.Matches(template).Select(m => m.Groups[1].Value).Where(n => args.ContainsKey(n)).Distinct(StringComparer.Ordinal).ToList();
            return names.Count < 1 ? "" : " with " + String.Join(" and ", names.Select(n => n + " '" + Plain(args[n]) + "'"));
        }

        private static ToolExecutionResult Error(string problem)
        {
            return new ToolExecutionResult { Result = "Error: " + problem + ".", IsError = true };
        }

        private static JsonObject? ParseRecord(string content)
        {
            try
            {
                using (JsonDocument doc = JsonText.Parse(content)) return JsonText.Node(doc.RootElement) as JsonObject;
            }
            catch (JsonException)
            {
                return null;
            }
        }

        private static string Write(JsonObject record)
        {
            using (MemoryStream ms = new MemoryStream())
            {
                using (Utf8JsonWriter w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping })) record.WriteTo(w);
                // The writer uses the line ending of the operating system. Line ends inside a text are escaped.
                return Encoding.UTF8.GetString(ms.ToArray()).Replace("\r\n", "\n", StringComparison.Ordinal);
            }
        }

        private ToolDefinition? Definition(string tool)
        {
            return _Definitions.FirstOrDefault(d => String.Equals(d.Name, tool, StringComparison.Ordinal));
        }

        private void Validate(ToolAction action, string where)
        {
            ToolDefinition? definition = Definition(action.Tool);
            if (definition == null) throw Invalid(where, "names a tool that the environment does not offer");
            HashSet<string> declared = Declared(definition, where);
            if (!String.IsNullOrEmpty(action.WhenArgumentMissing) && !declared.Contains(action.WhenArgumentMissing)) throw Invalid(where, "waits for a missing argument " + action.WhenArgumentMissing + ", which the tool does not have as a parameter");
            if (action.Where.Count > 0 && action.Kind != ToolActionEnum.Read) throw Invalid(where, "has conditions for a search, which only a read can have");
            foreach (KeyValuePair<string, string> field in action.Where)
            {
                if (field.Key.Split('.').Any(String.IsNullOrWhiteSpace)) throw Invalid(where, "has a condition without a field");
                if (field.Value == null) throw Invalid(where, "has no value for " + field.Key);
                if (Only(field.Value) != null) Placeholders(field.Value, declared, where);
                else if (!IsJson(field.Value)) throw Invalid(where, "has a value for " + field.Key + " that is neither one placeholder nor JSON");
            }
            if (action.Kind == ToolActionEnum.Check)
            {
                if (action.Rules.Count < 1) throw Invalid(where, "needs at least one rule");
                foreach (ToolRule? rule in action.Rules) Validate(rule ?? throw Invalid(where, "has a rule that is null"), declared, where);
            }
            else
            {
                if (String.IsNullOrWhiteSpace(action.Path)) throw Invalid(where, "needs a path");
                bool numbered = action.Kind == ToolActionEnum.Create && action.NewId != null;
                if (numbered && !IsPart(action.NewId!)) throw Invalid(where, "has a NewId that cannot be part of a path");
                if (numbered && !action.Path.Contains("{" + _New + "}", StringComparison.Ordinal)) throw Invalid(where, "has a NewId, so its path needs {new}");
                HashSet<string> known = numbered ? new HashSet<string>(declared, StringComparer.Ordinal) { _New } : declared;
                Placeholders(action.Path, known, where);
                bool writes = action.Kind != ToolActionEnum.Read;
                if (writes && action.Set.Count + action.Append.Count < 1) throw Invalid(where, "changes no field");
                foreach (KeyValuePair<string, string> field in action.Set.Concat(action.Append))
                {
                    if (field.Key.Split('.').Any(String.IsNullOrWhiteSpace)) throw Invalid(where, "has a field without a name");
                    if (field.Value == null) throw Invalid(where, "has no value for " + field.Key);
                    if (Only(field.Value) != null) Placeholders(field.Value, known, where);
                    else if (!IsJson(field.Value)) throw Invalid(where, "has a value for " + field.Key + " that is neither one placeholder nor JSON");
                }
                if (action.Success != null) Placeholders(action.Success, known, where);
                return;
            }
            if (action.Success != null) Placeholders(action.Success, declared, where);
        }

        private static void Validate(ToolRule rule, HashSet<string> declared, string where)
        {
            if (String.IsNullOrWhiteSpace(rule.Path)) throw Invalid(where, "has a rule without a path");
            if (String.IsNullOrWhiteSpace(rule.Message)) throw Invalid(where, "has a rule without a message");
            Placeholders(rule.Path, declared, where);
            bool field = rule.Kind == ToolRuleEnum.FieldIn || rule.Kind == ToolRuleEnum.FieldNotIn || rule.Kind == ToolRuleEnum.FieldRange || rule.Kind == ToolRuleEnum.FieldUnique;
            Placeholders(rule.Message, field ? new HashSet<string>(declared, StringComparer.Ordinal) { _Value } : declared, where);
            if (field && rule.Field.Split('.').Any(String.IsNullOrWhiteSpace)) throw Invalid(where, "has a field rule without a field");
            if (rule.Kind == ToolRuleEnum.FieldIn || rule.Kind == ToolRuleEnum.FieldNotIn)
            {
                if (rule.Values.Count < 1) throw Invalid(where, "has a rule without values");
                foreach (string? value in rule.Values) if (value == null || !IsJson(value)) throw Invalid(where, "has a rule with a value that is not JSON");
            }
            if (rule.Kind == ToolRuleEnum.FieldRange && (rule.Min == null && rule.Max == null || rule.Min > rule.Max)) throw Invalid(where, "has a rule without a valid range");
            if ((rule.Kind == ToolRuleEnum.TextContains || rule.Kind == ToolRuleEnum.TextMissing) && rule.Text.Length < 1) throw Invalid(where, "has a text rule without a text");
        }

        private static HashSet<string> Declared(ToolDefinition definition, string where)
        {
            HashSet<string> ret = new HashSet<string>(StringComparer.Ordinal);
            try
            {
                using (JsonDocument doc = JsonText.Parse(definition.ParametersSchemaJson))
                {
                    JsonElement properties;
                    if (doc.RootElement.ValueKind != JsonValueKind.Object) throw Invalid(where, "has a parameter schema that is not a JSON object");
                    if (doc.RootElement.TryGetProperty("properties", out properties) && properties.ValueKind == JsonValueKind.Object)
                        foreach (JsonProperty p in properties.EnumerateObject()) ret.Add(p.Name);
                    return ret;
                }
            }
            catch (JsonException)
            {
                throw Invalid(where, "has a parameter schema that is not JSON");
            }
        }

        private static void Placeholders(string text, HashSet<string> known, string where)
        {
            foreach (Match m in _Placeholder.Matches(text))
                if (!known.Contains(m.Groups[1].Value)) throw Invalid(where, "uses {" + m.Groups[1].Value + "}, which the tool does not have as a parameter");
        }

        private static bool IsJson(string text)
        {
            try
            {
                using (JsonText.Parse(text)) return true;
            }
            catch (JsonException)
            {
                return false;
            }
        }

        private static ArgumentException Invalid(string where, string problem)
        {
            return new ArgumentException(where + " " + problem + ".", "environment");
        }
    }
}
