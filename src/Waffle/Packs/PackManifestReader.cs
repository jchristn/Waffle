namespace Waffle.Packs
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text.Json;

    /// <summary>
    /// Reads waffle-pack.json. It keeps going after a mistake, so one pass reports all of them, each with its JSON path.
    /// Not thread safe; use one per manifest.
    /// </summary>
    internal sealed class PackManifestReader
    {
        private static readonly string[] _GraderTypes = new string[] { "command", "mutation", "byteComparison", "seededSet", "rubric" };
        private readonly List<PackProblem> _Problems;

        internal PackManifestReader(List<PackProblem> problems)
        {
            ArgumentNullException.ThrowIfNull(problems);
            _Problems = problems;
        }

        internal TaskPackManifest? Read(byte[] json)
        {
            ArgumentNullException.ThrowIfNull(json);
            if (json.Length > PackLimits.ManifestBytes)
            {
                Add("$", PackProblemCodes.ManifestTooLarge, "the manifest has more than " + PackLimits.ManifestBytes + " bytes", "limit", PackLimits.ManifestBytes.ToString(CultureInfo.InvariantCulture));
                return null;
            }
            ReadOnlyMemory<byte> text = json;
            if (json.Length >= 3 && json[0] == 0xEF && json[1] == 0xBB && json[2] == 0xBF) text = text.Slice(3);
            try
            {
                using (JsonDocument doc = JsonDocument.Parse(text, new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip, MaxDepth = 32 }))
                {
                    return Manifest(doc.RootElement);
                }
            }
            catch (JsonException ex)
            {
                Add("$", PackProblemCodes.NotJson, "is not valid JSON: " + ex.Message);
                return null;
            }
            catch (InvalidOperationException)
            {
                // Escapes such as a lone \ud800 parse as JSON but are not text.
                Add("$", PackProblemCodes.NotUnicode, "contains text that is not valid Unicode");
                return null;
            }
        }

        private TaskPackManifest? Manifest(JsonElement root)
        {
            Dictionary<string, JsonElement>? o = Object(root, "$", "$schema", "schemaVersion", "id", "name", "version", "domain", "description", "environment", "fixture", "toolchain", "checks", "verdicts", "tasks");
            if (o == null) return null;
            TaskPackManifest m = new TaskPackManifest();
            string? schema = Text(o, "$", "schemaVersion", true);
            if (schema != null && schema != "1.0") Add("$.schemaVersion", PackProblemCodes.SchemaVersion, "must be \"1.0\"");
            m.Id = Text(o, "$", "id", true) ?? "";
            m.Name = Text(o, "$", "name", true) ?? "";
            m.Version = Int(o, "$", "version", 1, 1000000, true) ?? 1;
            m.Domain = Text(o, "$", "domain", false);
            m.Description = Text(o, "$", "description", false);
            m.Environment = Map(o, "$", "environment");
            JsonElement el;
            if (!o.TryGetValue("fixture", out el)) Add("$.fixture", PackProblemCodes.Required, "is required");
            else
            {
                Dictionary<string, JsonElement>? f = Object(el, "$.fixture", "path");
                string? path = f == null ? null : Text(f, "$.fixture", "path", true);
                if (path != null) m.Fixture.Path = path;
            }
            foreach (KeyValuePair<string, JsonElement> tool in Items(o, "$", "toolchain", false)) m.Toolchain.Add(Tool(tool.Value, tool.Key));
            if (o.TryGetValue("checks", out el))
            {
                Dictionary<string, JsonElement>? c = Object(el, "$.checks", "build", "test");
                if (c != null)
                {
                    m.Checks.Build = Commands(c, "$.checks", "build", false);
                    m.Checks.Test = Commands(c, "$.checks", "test", false);
                }
            }
            m.Verdicts = Strings(o, "$", "verdicts") ?? new List<string>();
            foreach (KeyValuePair<string, JsonElement> task in Items(o, "$", "tasks", true)) m.Tasks.Add(Task(task.Value, task.Key));
            return m;
        }

        private PackTool Tool(JsonElement el, string path)
        {
            PackTool ret = new PackTool();
            Dictionary<string, JsonElement>? o = Object(el, path, "name", "executable", "arguments", "hint");
            if (o == null) return ret;
            ret.Name = Text(o, path, "name", true) ?? "";
            ret.Hint = Text(o, path, "hint", false);
            ret.Probe.Executable = Text(o, path, "executable", true) ?? "";
            ret.Probe.Arguments = Strings(o, path, "arguments") ?? new List<string>();
            return ret;
        }

        private PackTask Task(JsonElement el, string path)
        {
            PackTask ret = new PackTask();
            Dictionary<string, JsonElement>? o = Object(el, path, "id", "title", "labels", "difficulty", "system", "prompt", "attachments", "setup", "toolchain", "timeoutSeconds", "grader", "reference");
            if (o == null) return ret;
            ret.Id = Text(o, path, "id", true) ?? "";
            ret.Title = Text(o, path, "title", true) ?? "";
            ret.Labels = Map(o, path, "labels");
            ret.Difficulty = Text(o, path, "difficulty", false);
            ret.System = Text(o, path, "system", false, PackLimits.PromptChars);
            ret.Prompt = Text(o, path, "prompt", true, PackLimits.PromptChars) ?? "";
            ret.Attachments = Strings(o, path, "attachments") ?? new List<string>();
            ret.Setup = Text(o, path, "setup", false);
            ret.Toolchain = Strings(o, path, "toolchain");
            ret.TimeoutSeconds = Int(o, path, "timeoutSeconds", 1, 86400, false);
            JsonElement child;
            if (o.TryGetValue("grader", out child)) ret.Grader = Grader(child, path + ".grader");
            else Add(path + ".grader", PackProblemCodes.Required, "is required");
            if (o.TryGetValue("reference", out child))
            {
                Dictionary<string, JsonElement>? r = Object(child, path + ".reference", "overlay", "output");
                if (r != null)
                {
                    ret.Reference = new PackReference { Overlay = Text(r, path + ".reference", "overlay", false), Output = Text(r, path + ".reference", "output", false) };
                    if (ret.Reference.Overlay == null && ret.Reference.Output == null) Add(path + ".reference", PackProblemCodes.ReferenceEmpty, "needs an overlay, an output or both");
                }
            }
            return ret;
        }

        private PackGrader Grader(JsonElement el, string path)
        {
            PackGrader ret = new PackGrader();
            string type = "";
            JsonElement t;
            if (el.ValueKind == JsonValueKind.Object && el.TryGetProperty("type", out t) && t.ValueKind == JsonValueKind.String) type = t.GetString()!;
            string[] fields;
            switch (type)
            {
                case "command":
                    ret.Type = PackGraderTypeEnum.Command;
                    fields = new string[] { "type", "overlay", "commands" };
                    break;
                case "mutation":
                    ret.Type = PackGraderTypeEnum.Mutation;
                    fields = new string[] { "type", "overlay", "commands", "mutants" };
                    break;
                case "byteComparison":
                    ret.Type = PackGraderTypeEnum.ByteComparison;
                    fields = new string[] { "type", "files" };
                    break;
                case "seededSet":
                    ret.Type = PackGraderTypeEnum.SeededSet;
                    fields = new string[] { "type", "seeded", "minMatched", "maxFalsePositives", "matchAnywhere", "findingSections", "expectedVerdicts", "verdictTag", "verdictReader" };
                    break;
                case "rubric":
                    ret.Type = PackGraderTypeEnum.Rubric;
                    fields = new string[] { "type", "rubric", "outputSchema", "outputSchemaName" };
                    break;
                default:
                    if (el.ValueKind != JsonValueKind.Object) Add(path, PackProblemCodes.NotObject, "must be an object");
                    else Add(path + ".type", PackProblemCodes.CheckerUnknown, "must be one of " + String.Join(", ", _GraderTypes));
                    return ret;
            }
            Dictionary<string, JsonElement>? o = Object(el, path, fields);
            if (o == null) return ret;
            ret.Overlay = Text(o, path, "overlay", false);
            if (fields.Contains("commands")) ret.Commands = Commands(o, path, "commands", true);
            if (fields.Contains("mutants"))
            {
                foreach (KeyValuePair<string, JsonElement> item in Items(o, path, "mutants", true))
                {
                    PackMutant mutant = new PackMutant();
                    ret.Mutants.Add(mutant);
                    Dictionary<string, JsonElement>? c = Object(item.Value, item.Key, "id", "file", "find", "replace");
                    if (c == null) continue;
                    mutant.Id = Text(c, item.Key, "id", true) ?? "";
                    mutant.File = Text(c, item.Key, "file", true) ?? "";
                    mutant.Find = Raw(c, item.Key, "find", true) ?? "";
                    mutant.Replace = Raw(c, item.Key, "replace", true) ?? "";
                    if (c.ContainsKey("find") && mutant.Find.Length < 1) Add(item.Key + ".find", PackProblemCodes.Blank, "must not be empty");
                    else if (c.ContainsKey("replace") && mutant.Find == mutant.Replace) Add(item.Key + ".replace", PackProblemCodes.SameText, "must differ from find");
                }
            }
            if (fields.Contains("files"))
            {
                foreach (KeyValuePair<string, JsonElement> item in Items(o, path, "files", true))
                {
                    PackExpectedFile file = new PackExpectedFile();
                    ret.Files.Add(file);
                    Dictionary<string, JsonElement>? c = Object(item.Value, item.Key, "path", "expected");
                    if (c == null) continue;
                    file.Path = Text(c, item.Key, "path", true) ?? "";
                    file.Expected = Text(c, item.Key, "expected", true) ?? "";
                }
            }
            if (ret.Type == PackGraderTypeEnum.SeededSet)
            {
                foreach (KeyValuePair<string, JsonElement> item in Items(o, path, "seeded", false))
                {
                    PackSeededItem seeded = new PackSeededItem();
                    ret.Seeded.Add(seeded);
                    Dictionary<string, JsonElement>? c = Object(item.Value, item.Key, "id", "description", "keywords");
                    if (c == null) continue;
                    seeded.Id = Text(c, item.Key, "id", true) ?? "";
                    seeded.Description = Text(c, item.Key, "description", false);
                    seeded.Keywords = Strings(c, item.Key, "keywords") ?? new List<string>();
                    if (seeded.Keywords.Count < 1) Add(item.Key + ".keywords", PackProblemCodes.NoPhrases, "must list at least one phrase");
                }
                ret.MinMatched = Int(o, path, "minMatched", 0, 1000, false);
                ret.MaxFalsePositives = Int(o, path, "maxFalsePositives", 0, 1000, false) ?? 0;
                ret.MatchAnywhere = Bool(o, path, "matchAnywhere") ?? false;
                ret.FindingSections = Strings(o, path, "findingSections") ?? new List<string>();
                ret.ExpectedVerdicts = Strings(o, path, "expectedVerdicts") ?? new List<string>();
                ret.VerdictTag = Text(o, path, "verdictTag", false) ?? "VERDICT";
                ret.VerdictReader = Text(o, path, "verdictReader", false);
                if (ret.VerdictReader != null && o.ContainsKey("verdictTag")) Add(path + ".verdictTag", PackProblemCodes.VerdictTagUnused, "has no effect with verdictReader; use one of them");
            }
            if (ret.Type == PackGraderTypeEnum.Rubric)
            {
                ret.Rubric = Text(o, path, "rubric", true);
                ret.OutputSchemaName = Text(o, path, "outputSchemaName", false);
                if (ret.OutputSchemaName != null && o.ContainsKey("outputSchema")) Add(path + ".outputSchemaName", PackProblemCodes.AnswerFormTwice, "cannot be combined with outputSchema; use one of them");
                JsonElement schema;
                if (o.TryGetValue("outputSchema", out schema))
                {
                    PackSchemaChecker.Check(schema, path + ".outputSchema", _Problems);
                    ret.OutputSchema = schema.GetRawText();
                }
            }
            return ret;
        }

        private List<PackCommand> Commands(Dictionary<string, JsonElement> o, string path, string name, bool required)
        {
            List<PackCommand> ret = new List<PackCommand>();
            foreach (KeyValuePair<string, JsonElement> item in Items(o, path, name, required))
            {
                PackCommand command = new PackCommand();
                ret.Add(command);
                Dictionary<string, JsonElement>? c = Object(item.Value, item.Key, "executable", "arguments", "expectedExitCode", "timeoutSeconds");
                if (c == null) continue;
                command.Executable = Text(c, item.Key, "executable", true) ?? "";
                command.Arguments = Strings(c, item.Key, "arguments") ?? new List<string>();
                command.ExpectedExitCode = Int(c, item.Key, "expectedExitCode", -255, 255, false) ?? 0;
                command.TimeoutSeconds = Int(c, item.Key, "timeoutSeconds", 1, 7200, false) ?? 600;
            }
            return ret;
        }

        private Dictionary<string, JsonElement>? Object(JsonElement el, string path, params string[] allowed)
        {
            if (el.ValueKind != JsonValueKind.Object)
            {
                Add(path, PackProblemCodes.NotObject, "must be an object");
                return null;
            }
            Dictionary<string, JsonElement> ret = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
            HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (JsonProperty p in el.EnumerateObject())
            {
                string at = path + "." + Shorten(p.Name);
                if (!seen.Add(p.Name)) Add(at, PackProblemCodes.FieldTwice, "is given twice");
                else if (!allowed.Contains(p.Name)) Add(at, PackProblemCodes.FieldUnknown, "is not a known field; expected " + String.Join(", ", allowed), "value", Shorten(p.Name));
                else if (p.Value.ValueKind != JsonValueKind.Null) ret[p.Name] = p.Value;
            }
            return ret;
        }

        private List<KeyValuePair<string, JsonElement>> Items(Dictionary<string, JsonElement> o, string path, string name, bool required)
        {
            List<KeyValuePair<string, JsonElement>> ret = new List<KeyValuePair<string, JsonElement>>();
            string at = path + "." + name;
            JsonElement el;
            if (!o.TryGetValue(name, out el))
            {
                if (required) Add(at, PackProblemCodes.Required, "is required");
                return ret;
            }
            if (el.ValueKind != JsonValueKind.Array)
            {
                Add(at, PackProblemCodes.NotList, "must be a list");
                return ret;
            }
            int count = el.GetArrayLength();
            if (required && count < 1) Add(at, PackProblemCodes.ListEmpty, "must have at least one entry");
            if (count > PackLimits.ListItems) Add(at, PackProblemCodes.ListTooLong, "has " + count.ToString(CultureInfo.InvariantCulture) + " entries; the most allowed is " + PackLimits.ListItems, "limit", PackLimits.ListItems.ToString(CultureInfo.InvariantCulture));
            int i = 0;
            foreach (JsonElement item in el.EnumerateArray().Take(PackLimits.ListItems))
            {
                ret.Add(new KeyValuePair<string, JsonElement>(at + "[" + i.ToString(CultureInfo.InvariantCulture) + "]", item));
                i++;
            }
            return ret;
        }

        private List<string>? Strings(Dictionary<string, JsonElement> o, string path, string name)
        {
            if (!o.ContainsKey(name)) return null;
            List<string> ret = new List<string>();
            foreach (KeyValuePair<string, JsonElement> item in Items(o, path, name, false))
            {
                string? s = item.Value.ValueKind == JsonValueKind.String ? item.Value.GetString() : null;
                if (s == null) Add(item.Key, PackProblemCodes.NotText, "must be text");
                else if (s.Length > PackLimits.TextChars) Add(item.Key, PackProblemCodes.TextTooLong, "is longer than " + PackLimits.TextChars + " characters", "limit", PackLimits.TextChars.ToString(CultureInfo.InvariantCulture));
                else ret.Add(s);
            }
            return ret;
        }

        private Dictionary<string, string> Map(Dictionary<string, JsonElement> o, string path, string name)
        {
            Dictionary<string, string> ret = new Dictionary<string, string>(StringComparer.Ordinal);
            JsonElement el;
            if (!o.TryGetValue(name, out el)) return ret;
            string at = path + "." + name;
            if (el.ValueKind != JsonValueKind.Object)
            {
                Add(at, PackProblemCodes.NotObject, "must be an object with text values");
                return ret;
            }
            foreach (JsonProperty p in el.EnumerateObject())
            {
                string child = at + "." + Shorten(p.Name);
                if (p.Value.ValueKind != JsonValueKind.String) Add(child, PackProblemCodes.NotText, "must be text");
                else if (String.IsNullOrWhiteSpace(p.Name)) Add(at, PackProblemCodes.NameEmpty, "has an empty name");
                else if (!ret.TryAdd(p.Name, p.Value.GetString()!)) Add(child, PackProblemCodes.FieldTwice, "is given twice");
                if (ret.Count > PackLimits.ListItems)
                {
                    Add(at, PackProblemCodes.ListTooLong, "has more than " + PackLimits.ListItems + " entries", "limit", PackLimits.ListItems.ToString(CultureInfo.InvariantCulture));
                    break;
                }
            }
            return ret;
        }

        private string? Text(Dictionary<string, JsonElement> o, string path, string name, bool required, int max = PackLimits.TextChars)
        {
            string? s = Raw(o, path, name, required, max);
            if (s == null || s.Trim().Length > 0) return s;
            Add(path + "." + name, PackProblemCodes.Blank, "must not be empty");
            return null;
        }

        private string? Raw(Dictionary<string, JsonElement> o, string path, string name, bool required, int max = PackLimits.TextChars)
        {
            string at = path + "." + name;
            JsonElement el;
            if (!o.TryGetValue(name, out el))
            {
                if (required) Add(at, PackProblemCodes.Required, "is required");
                return null;
            }
            if (el.ValueKind != JsonValueKind.String)
            {
                Add(at, PackProblemCodes.NotText, "must be text");
                return null;
            }
            string s = el.GetString()!;
            if (s.Length <= max) return s;
            Add(at, PackProblemCodes.TextTooLong, "is longer than " + max + " characters", "limit", max.ToString(CultureInfo.InvariantCulture));
            return null;
        }

        private int? Int(Dictionary<string, JsonElement> o, string path, string name, int min, int max, bool required)
        {
            string at = path + "." + name;
            JsonElement el;
            if (!o.TryGetValue(name, out el))
            {
                if (required) Add(at, PackProblemCodes.Required, "is required");
                return null;
            }
            int value;
            if (el.ValueKind == JsonValueKind.Number && el.TryGetInt32(out value) && value >= min && value <= max) return value;
            Add(at, PackProblemCodes.NotWholeNumber, "must be a whole number from " + min.ToString(CultureInfo.InvariantCulture) + " to " + max.ToString(CultureInfo.InvariantCulture), "min", min.ToString(CultureInfo.InvariantCulture), "max", max.ToString(CultureInfo.InvariantCulture));
            return null;
        }

        private bool? Bool(Dictionary<string, JsonElement> o, string path, string name)
        {
            JsonElement el;
            if (!o.TryGetValue(name, out el)) return null;
            if (el.ValueKind == JsonValueKind.True) return true;
            if (el.ValueKind == JsonValueKind.False) return false;
            Add(path + "." + name, PackProblemCodes.NotYesNo, "must be true or false");
            return null;
        }

        private static string Shorten(string name)
        {
            return name.Length <= 80 ? name : name.Substring(0, 80) + "...";
        }

        private void Add(string path, string code, string message, params string[] parameters)
        {
            _Problems.Add(PackProblem.Of(path, code, message, parameters));
        }
    }
}
