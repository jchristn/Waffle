namespace Waffle.Configuration
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.IO;
    using System.Linq;
    using System.Text;
    using System.Text.Encodings.Web;
    using System.Text.Json;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Exceptions;

    /// <summary>
    /// Reads and writes run profiles (schemas/waffle-run-profile-1.0.schema.json). Reading reports every problem at once,
    /// each with its JSON path. Thread safe.
    /// </summary>
    public static class RunProfileJson
    {
        private static readonly Dictionary<RunStepEnum, List<KeyValuePair<string, SettingScopeEnum>>> _ScopeNames = new Dictionary<RunStepEnum, List<KeyValuePair<string, SettingScopeEnum>>>
        {
            { RunStepEnum.Behavior, CaseScopeNames() },
            { RunStepEnum.Judging, CaseScopeNames() },
            { RunStepEnum.Performance, new List<KeyValuePair<string, SettingScopeEnum>> { new KeyValuePair<string, SettingScopeEnum>("probes", SettingScopeEnum.Probe) } },
            { RunStepEnum.Packs, new List<KeyValuePair<string, SettingScopeEnum>> { new KeyValuePair<string, SettingScopeEnum>("packs", SettingScopeEnum.Pack), new KeyValuePair<string, SettingScopeEnum>("tasks", SettingScopeEnum.Task) } }
        };

        /// <summary>
        /// Parse a profile.
        /// </summary>
        /// <param name="json">JSON text.</param>
        /// <returns>Profile.</returns>
        /// <exception cref="WaffleConfigurationException">The JSON is invalid. The message lists every problem.</exception>
        public static RunProfile Parse(string json)
        {
            ArgumentNullException.ThrowIfNull(json);
            List<string> problems = new List<string>();
            RunProfile? profile = TryParse(json, problems);
            if (problems.Count > 0 || profile == null) throw new WaffleConfigurationException("The run profile is invalid: " + String.Join("; ", problems));
            return profile;
        }

        /// <summary>
        /// Parse a profile and collect problems instead of throwing.
        /// </summary>
        /// <param name="json">JSON text.</param>
        /// <param name="problems">Receives one entry per problem. Not null.</param>
        /// <returns>The profile as far as it could be read, or null when the text is not a JSON object.</returns>
        public static RunProfile? TryParse(string? json, List<string> problems)
        {
            ArgumentNullException.ThrowIfNull(problems);
            if (String.IsNullOrWhiteSpace(json))
            {
                problems.Add("$: the profile is empty");
                return null;
            }
            try
            {
                using (JsonDocument doc = JsonDocument.Parse(json, new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip, MaxDepth = 16 }))
                {
                    if (doc.RootElement.ValueKind != JsonValueKind.Object)
                    {
                        problems.Add("$: must be an object");
                        return null;
                    }
                    return ReadProfile(doc.RootElement, problems);
                }
            }
            catch (JsonException ex)
            {
                problems.Add("$: not valid JSON: " + ex.Message);
                return null;
            }
        }

        /// <summary>
        /// Read a profile file.
        /// </summary>
        /// <param name="path">Path.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Profile.</returns>
        /// <exception cref="WaffleConfigurationException">The file is missing or invalid.</exception>
        public static async Task<RunProfile> ReadFileAsync(string path, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(path);
            if (String.IsNullOrWhiteSpace(path) || !File.Exists(path)) throw new WaffleConfigurationException("Run profile '" + path + "' does not exist.");
            return Parse(await File.ReadAllTextAsync(path, Encoding.UTF8, token).ConfigureAwait(false));
        }

        /// <summary>
        /// Write a profile. Settings appear in catalog order, so equal profiles give equal text.
        /// </summary>
        /// <param name="profile">Profile. Not null.</param>
        /// <param name="indented">True for indented JSON.</param>
        /// <returns>JSON.</returns>
        public static string Serialize(RunProfile profile, bool indented = true)
        {
            ArgumentNullException.ThrowIfNull(profile);
            using (MemoryStream ms = new MemoryStream())
            {
                using (Utf8JsonWriter w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = indented, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping }))
                {
                    w.WriteStartObject();
                    w.WriteString("schemaVersion", profile.SchemaVersion);
                    w.WriteString("name", profile.Name);
                    if (profile.Description != null) w.WriteString("description", profile.Description);
                    if (profile.Selection != null)
                    {
                        w.WriteStartArray("selection");
                        foreach (string s in profile.Selection) w.WriteStringValue(s);
                        w.WriteEndArray();
                    }
                    if (HasValues(profile.Defaults))
                    {
                        w.WriteStartObject("defaults");
                        WriteSettings(w, profile.Defaults);
                        w.WriteEndObject();
                    }
                    if (profile.Steps.Count > 0)
                    {
                        w.WriteStartObject("steps");
                        foreach (RunStepEnum step in profile.Steps.Keys.OrderBy(k => (int)k))
                        {
                            StepProfile? sp = profile.Steps[step];
                            if (sp == null) continue;
                            w.WriteStartObject(RunProfileResolver.StepName(step));
                            WriteSettings(w, sp.Settings);
                            foreach (KeyValuePair<string, SettingScopeEnum> scope in _ScopeNames[step])
                            {
                                Dictionary<string, RunSettings>? named;
                                if (!sp.Scopes.TryGetValue(scope.Value, out named) || named == null || named.Count < 1) continue;
                                w.WriteStartObject(scope.Key);
                                foreach (string name in named.Keys.OrderBy(k => k, StringComparer.Ordinal))
                                {
                                    if (named[name] == null) continue;
                                    w.WriteStartObject(name);
                                    WriteSettings(w, named[name]);
                                    w.WriteEndObject();
                                }
                                w.WriteEndObject();
                            }
                            w.WriteEndObject();
                        }
                        w.WriteEndObject();
                    }
                    w.WriteEndObject();
                }
                return Encoding.UTF8.GetString(ms.ToArray());
            }
        }

        /// <summary>
        /// Whether any setting is given.
        /// </summary>
        /// <param name="settings">Settings. Not null.</param>
        /// <returns>True when at least one is.</returns>
        public static bool HasValues(RunSettings settings)
        {
            ArgumentNullException.ThrowIfNull(settings);
            return RunSettingCatalog.All.Any(d => d.Get(settings) != null);
        }

        /// <summary>
        /// Check a profile built in code: that each setting is allowed where it is given, and that each scope belongs to its
        /// step.
        /// </summary>
        /// <param name="profile">Profile. Not null.</param>
        /// <returns>Problems, each with its JSON path. Empty when the profile is valid.</returns>
        public static List<string> Validate(RunProfile profile)
        {
            ArgumentNullException.ThrowIfNull(profile);
            List<string> problems = new List<string>();
            foreach (KeyValuePair<RunStepEnum, StepProfile> step in profile.Steps.Where(s => s.Value != null).OrderBy(s => (int)s.Key))
            {
                foreach (SettingScopeEnum scope in step.Value.Scopes.Keys.Where(k => !_ScopeNames[step.Key].Any(n => n.Value == k)).OrderBy(k => (int)k))
                    problems.Add("$.steps." + RunProfileResolver.StepName(step.Key) + ": the step has no " + ScopeLabel(scope) + " scope");
            }
            TryParse(Serialize(profile, false), problems);
            return problems;
        }

        /// <summary>
        /// The property that holds a scope in the file format, such as dimensions.
        /// </summary>
        /// <param name="step">Step.</param>
        /// <param name="scope">Scope.</param>
        /// <returns>Property name, or null when the step has no such scope.</returns>
        public static string? ScopeProperty(RunStepEnum step, SettingScopeEnum scope)
        {
            Guard.Defined(step, nameof(step));
            Guard.Defined(scope, nameof(scope));
            foreach (KeyValuePair<string, SettingScopeEnum> n in _ScopeNames[step]) if (n.Value == scope) return n.Key;
            return null;
        }

        private static List<KeyValuePair<string, SettingScopeEnum>> CaseScopeNames()
        {
            return new List<KeyValuePair<string, SettingScopeEnum>>
            {
                new KeyValuePair<string, SettingScopeEnum>("dimensions", SettingScopeEnum.Dimension),
                new KeyValuePair<string, SettingScopeEnum>("subDimensions", SettingScopeEnum.SubDimension),
                new KeyValuePair<string, SettingScopeEnum>("templates", SettingScopeEnum.Template)
            };
        }

        private static RunProfile ReadProfile(JsonElement root, List<string> problems)
        {
            RunProfile p = new RunProfile();
            foreach (JsonProperty prop in root.EnumerateObject())
            {
                string path = "$." + prop.Name;
                switch (prop.Name)
                {
                    case "$schema":
                        break;
                    case "schemaVersion":
                        if (prop.Value.ValueKind != JsonValueKind.String || prop.Value.GetString() != "1.0") problems.Add(path + ": must be \"1.0\"");
                        break;
                    case "name":
                        string? name = prop.Value.ValueKind == JsonValueKind.String ? prop.Value.GetString() : null;
                        if (!String.IsNullOrWhiteSpace(name)) p.Name = name;
                        else if (name == null) problems.Add(path + ": must be text");
                        break;
                    case "description":
                        if (prop.Value.ValueKind == JsonValueKind.String) p.Description = prop.Value.GetString();
                        else if (prop.Value.ValueKind != JsonValueKind.Null) problems.Add(path + ": must be text");
                        break;
                    case "selection":
                        if (prop.Value.ValueKind == JsonValueKind.Null) break;
                        if (prop.Value.ValueKind != JsonValueKind.Array || prop.Value.GetArrayLength() < 1 || prop.Value.EnumerateArray().Any(e => e.ValueKind != JsonValueKind.String || String.IsNullOrWhiteSpace(e.GetString())))
                            problems.Add(path + ": must be a list of dimensions, groups or template ids");
                        else p.Selection = prop.Value.EnumerateArray().Select(e => e.GetString()!).ToList();
                        break;
                    case "defaults":
                        p.Defaults = ReadSettings(prop.Value, path, null, SettingScopeEnum.Run, null, problems);
                        break;
                    case "steps":
                        ReadSteps(prop.Value, path, p, problems);
                        break;
                    default:
                        problems.Add(path + ": unknown property");
                        break;
                }
            }
            if (String.IsNullOrWhiteSpace(p.Name)) problems.Add("$.name: is required");
            return p;
        }

        private static void ReadSteps(JsonElement el, string path, RunProfile p, List<string> problems)
        {
            if (el.ValueKind != JsonValueKind.Object)
            {
                problems.Add(path + ": must be an object");
                return;
            }
            foreach (JsonProperty prop in el.EnumerateObject())
            {
                string stepPath = path + "." + prop.Name;
                RunStepEnum? step = null;
                foreach (RunStepEnum s in _ScopeNames.Keys) if (RunProfileResolver.StepName(s) == prop.Name) step = s;
                if (step == null)
                {
                    problems.Add(stepPath + ": unknown step; valid steps: " + String.Join(", ", _ScopeNames.Keys.Select(RunProfileResolver.StepName)));
                    continue;
                }
                StepProfile sp = p.Step(step.Value);
                Dictionary<string, SettingScopeEnum> scopeNames = _ScopeNames[step.Value].ToDictionary(k => k.Key, k => k.Value, StringComparer.Ordinal);
                sp.Settings = ReadSettings(prop.Value, stepPath, step, SettingScopeEnum.Step, scopeNames.Keys, problems);
                if (prop.Value.ValueKind != JsonValueKind.Object) continue;
                foreach (JsonProperty scope in prop.Value.EnumerateObject())
                {
                    SettingScopeEnum kind;
                    if (!scopeNames.TryGetValue(scope.Name, out kind)) continue;
                    string scopePath = stepPath + "." + scope.Name;
                    if (scope.Value.ValueKind != JsonValueKind.Object)
                    {
                        problems.Add(scopePath + ": must be an object");
                        continue;
                    }
                    foreach (JsonProperty named in scope.Value.EnumerateObject())
                    {
                        string namedPath = scopePath + "['" + named.Name + "']";
                        if (String.IsNullOrWhiteSpace(named.Name))
                        {
                            problems.Add(scopePath + ": a name must not be empty");
                            continue;
                        }
                        RunSettings target = sp.For(kind, named.Name);
                        RunSettings read = ReadSettings(named.Value, namedPath, step, kind, null, problems);
                        foreach (RunSettingDescriptor d in RunSettingCatalog.All)
                        {
                            object? v = d.Get(read);
                            if (v != null) d.Set(target, v);
                        }
                    }
                }
            }
        }

        private static RunSettings ReadSettings(JsonElement el, string path, RunStepEnum? step, SettingScopeEnum scope, ICollection<string>? ignore, List<string> problems)
        {
            RunSettings ret = new RunSettings();
            if (el.ValueKind != JsonValueKind.Object)
            {
                problems.Add(path + ": must be an object");
                return ret;
            }
            foreach (JsonProperty prop in el.EnumerateObject())
            {
                if (ignore != null && ignore.Contains(prop.Name)) continue;
                if (prop.Name == "limits" && prop.Value.ValueKind == JsonValueKind.Object)
                {
                    foreach (JsonProperty limit in prop.Value.EnumerateObject()) ReadSetting(limit.Value, path + ".limits." + limit.Name, "limits." + limit.Name, step, scope, ret, problems);
                    continue;
                }
                ReadSetting(prop.Value, path + "." + prop.Name, prop.Name, step, scope, ret, problems);
            }
            return ret;
        }

        private static void ReadSetting(JsonElement el, string path, string name, RunStepEnum? step, SettingScopeEnum scope, RunSettings target, List<string> problems)
        {
            RunSettingDescriptor? d = RunSettingCatalog.Find(name);
            if (d == null)
            {
                problems.Add(path + ": unknown setting");
                return;
            }
            if (step != null && !RunProfileResolver.Uses(d, step.Value))
            {
                problems.Add(path + ": the " + RunProfileResolver.StepName(step.Value) + " step does not use this setting; it applies to " + String.Join(", ", d.Steps.Select(RunProfileResolver.StepName)));
                return;
            }
            if (!d.Scopes.Contains(scope))
            {
                problems.Add(path + ": cannot be set here; it is accepted at " + String.Join(", ", d.Scopes.Select(ScopeLabel)));
                return;
            }
            if (el.ValueKind == JsonValueKind.Null) return;
            string? typeProblem;
            object? value = Convert(d, el, out typeProblem);
            string? problem = typeProblem ?? d.Validate(value);
            if (problem != null)
            {
                problems.Add(path + ": " + problem);
                return;
            }
            d.Set(target, value);
        }

        private static string ScopeLabel(SettingScopeEnum scope)
        {
            return scope == SettingScopeEnum.SubDimension ? "sub-dimension" : scope.ToString().ToLowerInvariant();
        }

        private static object? Convert(RunSettingDescriptor d, JsonElement el, out string? problem)
        {
            problem = null;
            long whole;
            switch (d.Type)
            {
                case SettingValueTypeEnum.Integer:
                    if (el.ValueKind != JsonValueKind.Number || !el.TryGetInt64(out whole))
                    {
                        problem = "must be a whole number";
                        return null;
                    }
                    if (d.Name.StartsWith("limits.", StringComparison.Ordinal)) return whole;
                    if (whole < Int32.MinValue || whole > Int32.MaxValue)
                    {
                        problem = "is out of range (was " + whole.ToString(CultureInfo.InvariantCulture) + ")";
                        return null;
                    }
                    return (int)whole;
                case SettingValueTypeEnum.Number:
                    if (el.ValueKind != JsonValueKind.Number)
                    {
                        problem = "must be a number";
                        return null;
                    }
                    decimal money;
                    if (d.Name == "limits.maxCostUsd")
                    {
                        if (el.TryGetDecimal(out money)) return money;
                        problem = "is out of range";
                        return null;
                    }
                    return el.GetDouble();
                case SettingValueTypeEnum.Boolean:
                    if (el.ValueKind == JsonValueKind.True || el.ValueKind == JsonValueKind.False) return el.GetBoolean();
                    problem = "must be true or false";
                    return null;
                case SettingValueTypeEnum.IntegerList:
                    int item = 0;
                    if (el.ValueKind != JsonValueKind.Array || el.EnumerateArray().Any(e => e.ValueKind != JsonValueKind.Number || !e.TryGetInt32(out item)))
                    {
                        problem = "must be a list of whole numbers";
                        return null;
                    }
                    return el.EnumerateArray().Select(e => e.GetInt32()).ToList();
                default:
                    if (el.ValueKind == JsonValueKind.String) return el.GetString();
                    problem = "must be text";
                    return null;
            }
        }

        private static void WriteSettings(Utf8JsonWriter w, RunSettings settings)
        {
            foreach (RunSettingDescriptor d in RunSettingCatalog.All)
            {
                if (d.Name.StartsWith("limits.", StringComparison.Ordinal)) continue;
                object? v = d.Get(settings);
                if (v == null) continue;
                w.WritePropertyName(d.Name);
                WriteValue(w, v);
            }
            List<RunSettingDescriptor> limits = RunSettingCatalog.All.Where(d => d.Name.StartsWith("limits.", StringComparison.Ordinal) && d.Get(settings) != null).ToList();
            if (limits.Count < 1) return;
            w.WriteStartObject("limits");
            foreach (RunSettingDescriptor d in limits)
            {
                w.WritePropertyName(d.Name.Substring(7));
                WriteValue(w, d.Get(settings)!);
            }
            w.WriteEndObject();
        }

        private static void WriteValue(Utf8JsonWriter w, object value)
        {
            switch (value)
            {
                case int i: w.WriteNumberValue(i); break;
                case long l: w.WriteNumberValue(l); break;
                case double d: w.WriteNumberValue(d); break;
                case decimal m: w.WriteNumberValue(m); break;
                case bool b: w.WriteBooleanValue(b); break;
                case List<int> list:
                    w.WriteStartArray();
                    foreach (int i in list) w.WriteNumberValue(i);
                    w.WriteEndArray();
                    break;
                default: w.WriteStringValue(value.ToString()); break;
            }
        }
    }
}
