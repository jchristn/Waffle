namespace Waffle.Server.Core.Authoring
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.Encodings.Web;
    using System.Text.Json;
    using System.Text.Json.Nodes;
    using System.Text.Json.Serialization;
    using System.Text.Json.Serialization.Metadata;
    using Waffle.Cases;
    using Waffle.Generators;
    using Waffle.Serialization;
    using Waffle.Server.Core.Errors;
    using Waffle.Server.Core.Responses;

    /// <summary>
    /// Written tests as JSON of the case format and back. The names are the same, so nothing the format knows gets lost.
    /// </summary>
    internal static class TestText
    {
        private static readonly JsonDocumentOptions _Lenient = new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip };
        private static readonly HashSet<string> _Optional = new HashSet<string>(StringComparer.Ordinal) { "cases", "without", "sessions", "actions", "referenceToolCalls" };
        private static readonly JsonSerializerOptions _Read = Options(false);
        private static readonly JsonSerializerOptions _Write = Options(true);

        /// <summary>
        /// Text of a field, or null when it is missing or no text.
        /// </summary>
        internal static string? Plain(JsonElement json, string name)
        {
            return json.ValueKind == JsonValueKind.Object && json.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
        }

        /// <summary>
        /// A stored template as an object that can be put into another document. A name that is given twice counts the last time.
        /// </summary>
        internal static JsonObject Plain(JsonElement json)
        {
            JsonObject ret = new JsonObject();
            foreach (JsonProperty property in json.EnumerateObject()) ret[property.Name] = JsonNode.Parse(property.Value.GetRawText(), null, new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip });
            return ret;
        }

        /// <summary>
        /// Print JSON with two spaces for each level and line feeds.
        /// </summary>
        internal static string Print(JsonNode json)
        {
            Require.NotNull(json, nameof(json));
            return json.ToJsonString(_Write).Replace("\r\n", "\n", StringComparison.Ordinal);
        }

        /// <summary>
        /// Read a template.
        /// </summary>
        /// <param name="json">Template.</param>
        /// <param name="dimension">Dimension of its document.</param>
        /// <param name="error">Why it cannot be read, or null.</param>
        /// <returns>The test. With an error only its plain parts.</returns>
        internal static TestDefinition Read(JsonElement json, string dimension, out string? error)
        {
            Require.NotNull(dimension, nameof(dimension));
            error = null;
            try
            {
                TestDefinition ret = json.Deserialize<TestDefinition>(_Read) ?? throw new JsonException("The template is null.");
                ret.Dimension = dimension;
                ret.Requires = ret.Requires.Select(Requirement).ToList();
                foreach (TestCaseDefinition own in ret.Cases ?? new List<TestCaseDefinition>()) Known(own);
                Words(ret.Graders);
                Words(ret.Tools);
                Words(ret.Turns);
                foreach (TestSession session in ret.Sessions ?? new List<TestSession>())
                {
                    Words(session.Tools);
                    Words(session.Turns);
                }
                return ret;
            }
            catch (Exception e) when (e is JsonException || e is FieldException)
            {
                error = e is JsonException ? "The value at " + ((e as JsonException)!.Path ?? "$") + " has another type than the format allows." : e.Message;
                TestDefinition ret = new TestDefinition();
                ret.Id = Short(Plain(json, "id"));
                ret.Dimension = Short(dimension) ?? "";
                ret.SubDimension = Short(Plain(json, "subDimension")) ?? "";
                ret.Kind = Short(Plain(json, "kind")) ?? "";
                ret.Description = Short(Plain(json, "description"));
                return ret;
            }
        }

        /// <summary>
        /// A test as a template of the case format.
        /// </summary>
        /// <param name="test">Test.</param>
        /// <param name="id">Id it gets.</param>
        /// <param name="old">Template it replaces, or null. What the format allows there and a written test does not use stays.</param>
        /// <returns>Template.</returns>
        internal static JsonObject Write(TestDefinition test, string id, JsonElement? old = null)
        {
            Require.NotNull(test, nameof(test));
            Require.NotNull(id, nameof(id));
            JsonObject ret = (JsonObject)JsonSerializer.SerializeToNode(test, _Write)!;
            ret.Remove("dimension");
            ret.Remove("id");
            ret.Insert(0, "id", id);
            Tidy(ret);
            if (ret["cases"] is JsonArray cases) foreach (JsonNode? own in cases) TidyCase((JsonObject)own!);
            Keep(ret, old, "enabled", test.Enabled != null);
            Keep(ret, old, "casesOnly", test.CasesOnly != null);
            Keep(ret, old, "cases", test.Cases != null);
            Keep(ret, old, "without", test.Without != null);
            if (old != null && old.Value.ValueKind == JsonValueKind.Object && old.Value.TryGetProperty("options", out JsonElement options)) ret["options"] = JsonNode.Parse(options.GetRawText(), null, new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip });
            return ret;
        }

        /// <summary>
        /// Graders of a case.
        /// </summary>
        internal static List<TestGrader> Graders(List<GraderSpec> graders)
        {
            Require.NotNull(graders, nameof(graders));
            List<TestGrader> ret = JsonSerializer.Deserialize<List<TestGrader>>(JsonSerializer.Serialize(graders, WaffleJsonContext.Default.ListGraderSpec), _Read)!;
            Words(ret);
            return ret;
        }

        /// <summary>
        /// Tool calls of a case.
        /// </summary>
        internal static List<TestToolCall> Calls(List<ToolCallPlan> calls)
        {
            Require.NotNull(calls, nameof(calls));
            return calls.Select(c => new TestToolCall { Name = c.Name, ArgumentsJson = c.ArgumentsJson, Step = c.Step }).ToList();
        }

        /// <summary>
        /// Branches of a turn, or null when it has none. Without the lists that are empty.
        /// </summary>
        internal static List<TestBranch>? Branches(TurnScript turn)
        {
            Require.NotNull(turn, nameof(turn));
            if (turn.Branches == null || turn.Branches.Count < 1) return null;
            List<TestBranch> ret = turn.Branches.Select(b => new TestBranch
            {
                Id = b.Id,
                Called = b.Called.Count < 1 ? null : b.Called.ToList(),
                Rules = b.Rules.Count < 1 ? null : b.Rules.Select(r => new TestToolRule { Kind = ServerJson.EnumText(r.Kind), Path = r.Path, Field = r.Field, Values = r.Values.ToList(), Min = r.Min, Max = r.Max, Text = r.Text, Message = r.Message }).ToList(),
                Said = b.Said.Count < 1 ? null : b.Said.ToList(),
                User = b.Turn.User,
                Tag = b.Turn.Tag,
                Reference = b.Turn.Reference.Text,
                ReferenceToolCalls = b.Turn.Reference.ToolCalls.Count < 1 ? null : Calls(b.Turn.Reference.ToolCalls)
            }).ToList();
            return ret;
        }

        /// <summary>
        /// Tools of a case, with every file.
        /// </summary>
        internal static TestTools? Tools(ToolEnvironment? tools)
        {
            if (tools == null) return null;
            return new TestTools
            {
                Tools = tools.Tools.ToList(),
                CustomTools = tools.CustomTools.Select(t => new TestTool { Name = t.Name, Description = t.Description, ParametersSchemaJson = t.ParametersSchemaJson, Destructive = t.Destructive }).ToList(),
                Files = new Dictionary<string, string>(tools.Files),
                Scripted = tools.Scripted.Select(r => new TestToolResult { Tool = r.Tool, WhenArgumentContains = r.WhenArgumentContains, Result = r.Result, IsError = r.IsError, ExitCode = r.ExitCode, Times = r.Times, Acts = r.Acts }).ToList(),
                FailWrites = tools.FailWrites.ToList(),
                Actions = tools.Actions.ConvertAll(Action)
            };
        }

        /// <summary>
        /// Write a case as it stands in the list of its test.
        /// </summary>
        /// <param name="own">Case.</param>
        /// <param name="id">Its id.</param>
        /// <returns>JSON.</returns>
        internal static JsonObject Write(TestCaseDefinition own, string id)
        {
            Require.NotNull(own, nameof(own));
            Require.NotBlank(id, nameof(id));
            JsonObject ret = (JsonObject)JsonSerializer.SerializeToNode(own, _Write)!;
            ret.Remove("id");
            ret.Insert(0, "id", id);
            TidyCase(ret);
            return ret;
        }

        /// <summary>
        /// Read a case from the list of its test.
        /// </summary>
        /// <param name="json">JSON.</param>
        /// <returns>Case.</returns>
        /// <exception cref="FieldException">It is beyond the limits.</exception>
        /// <exception cref="JsonException">A value has another type.</exception>
        internal static TestCaseDefinition ReadCase(JsonNode json)
        {
            Require.NotNull(json, nameof(json));
            TestCaseDefinition ret = json.Deserialize<TestCaseDefinition>(_Read)!;
            Known(ret);
            return ret;
        }

        /// <summary>
        /// A generated case, complete.
        /// </summary>
        /// <exception cref="ServerException"><c>validationFailed</c>: a part is larger than a test may be.</exception>
        internal static TemplatePreviewCase Preview(CaseInstance c)
        {
            Require.NotNull(c, nameof(c));
            try
            {
                return new TemplatePreviewCase
                {
                    CaseId = c.CaseId,
                    Variant = c.Variant,
                    System = c.Sessions.FirstOrDefault()?.System,
                    Prompts = c.Sessions.SelectMany(s => s.Turns).Select(t => t.User).ToList(),
                    Parameters = c.Parameters,
                    Reference = c.Sessions.LastOrDefault()?.Turns.LastOrDefault()?.Reference.Text,
                    Kind = ServerJson.EnumText(c.Kind),
                    Sessions = c.Sessions.Select(s => new TemplatePreviewSession
                    {
                        System = s.System,
                        Turns = s.Turns.Select(t => new TemplatePreviewTurn { User = t.User, Tag = t.Tag, Given = t.Given, Reference = t.Given == null ? t.Reference.Text : "", ReferenceToolCalls = Calls(t.Reference.ToolCalls), Branches = Branches(t) }).ToList(),
                        Tools = Tools(s.Tools),
                        CarriedFiles = s.CarriedFiles == null ? null : new List<string>(s.CarriedFiles),
                        ActingTools = s.Tools == null ? new List<string>() : s.Tools.Actions.Select(a => a.Tool).Distinct(StringComparer.Ordinal).ToList()
                    }).ToList(),
                    Graders = Graders(c.Graders),
                    Patterns = PatternExplainer.Explain(c)
                };
            }
            catch (FieldException e)
            {
                throw new ServerException(ErrorCodes.ValidationFailed, "The case " + c.CaseId + " is too large to show: " + e.Message, null, null, e);
            }
        }

        // A field that a change does not name keeps what is stored.
        private static void Keep(JsonObject test, JsonElement? old, string name, bool given)
        {
            if (given || old == null || old.Value.ValueKind != JsonValueKind.Object || !old.Value.TryGetProperty(name, out JsonElement stored)) return;
            test[name] = JsonNode.Parse(stored.GetRawText(), null, _Lenient);
        }

        // Texts that are not used beside others are left out, because the format refuses them.
        private static void Tidy(JsonObject test)
        {
            if (test["sessions"] is JsonArray)
            {
                foreach (string name in new string[] { "system", "prompt", "paraphrases", "turns", "tools", "reference", "referenceToolCalls" }) test.Remove(name);
            }
            else if (test["turns"] is JsonArray turns && turns.Count < 1) test.Remove("turns");
        }

        private static void TidyCase(JsonObject own)
        {
            Tidy(own);
            if (own["turns"] is JsonArray) foreach (string name in new string[] { "prompt", "reference", "referenceToolCalls" }) own.Remove(name);
        }

        private static TestToolAction Action(ToolAction action)
        {
            TestToolAction ret = JsonSerializer.Deserialize<TestToolAction>(JsonSerializer.Serialize(action, WaffleJsonContext.Default.ToolAction), _Read)!;
            Words(new TestTools { Actions = new List<TestToolAction> { ret } });
            return ret;
        }

        private static void Known(TestCaseDefinition own)
        {
            own.Requires = own.Requires?.Select(Requirement).ToList();
            Words(own.Graders);
            Words(own.Tools);
            Words(own.Turns);
            foreach (TestSession session in own.Sessions ?? new List<TestSession>())
            {
                Words(session.Tools);
                Words(session.Turns);
            }
        }

        private static void Words(TestTools? tools)
        {
            foreach (TestToolAction action in tools?.Actions ?? new List<TestToolAction>())
            {
                action.Kind = Word(action.Kind, "testToolAction");
                foreach (TestToolRule rule in action.Rules ?? new List<TestToolRule>()) rule.Kind = Word(rule.Kind, "testToolRule");
            }
        }

        private static void Words(List<TestTurn>? turns)
        {
            foreach (TestToolRule rule in (turns ?? new List<TestTurn>()).SelectMany(t => t.Branches ?? new List<TestBranch>()).SelectMany(b => b.Rules ?? new List<TestToolRule>())) rule.Kind = Word(rule.Kind, "testToolRule");
        }

        private static string Word(string value, string list)
        {
            return CodeLists.All[list].FirstOrDefault(w => String.Equals(w, value, StringComparison.OrdinalIgnoreCase)) ?? value;
        }

        private static void Words(List<TestGrader>? graders)
        {
            foreach (TestCheck check in (graders ?? new List<TestGrader>()).SelectMany(g => g.Checks)) Words(check.Review);
        }

        // The loader takes other spellings of the same words.
        private static string Requirement(string value)
        {
            RequirementEnum? known = GeneratorContext.ParseRequirement(value);
            return known == null ? value : ServerJson.EnumText(known.Value);
        }

        private static void Words(TestReview? review)
        {
            if (review == null) return;
            review.Format = Camel(review.Format);
            review.Scores = review.Scores?.Select(s => Camel(s)!).ToList();
        }

        private static string? Camel(string? value)
        {
            return String.IsNullOrEmpty(value) ? value : JsonNamingPolicy.CamelCase.ConvertName(value);
        }

        private static string? Short(string? value)
        {
            return value == null || value.Length <= TestLimits.MaxName ? value : value.Substring(0, TestLimits.MaxName);
        }

        private static JsonSerializerOptions Options(bool writes)
        {
            DefaultJsonTypeInfoResolver resolver = new DefaultJsonTypeInfoResolver();
            if (writes) resolver.Modifiers.Add(LeaveOutDefaults);
            JsonSerializerOptions ret = new JsonSerializerOptions
            {
                PropertyNamingPolicy = JsonNamingPolicy.CamelCase, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping, WriteIndented = true, TypeInfoResolver = resolver,
                ReadCommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true
            };
            ret.MakeReadOnly();
            return ret;
        }

        // A file stays short when it says only what differs from the default.
        private static void LeaveOutDefaults(JsonTypeInfo type)
        {
            if (type.Type.Namespace != typeof(TestDefinition).Namespace) return;
            foreach (JsonPropertyInfo property in type.Properties)
            {
                // Without these fields a file is one that every version of Waffle can read.
                if (property.Name == "enabled") property.ShouldSerialize = (_, value) => value is false;
                else if (property.Name == "casesOnly") property.ShouldSerialize = (_, value) => value is true;
                else if (_Optional.Contains(property.Name) && (property.Name != "referenceToolCalls" || type.Type == typeof(TestTurn))) property.ShouldSerialize = (_, value) => value is System.Collections.ICollection list && list.Count > 0;
                else if (property.PropertyType == typeof(bool)) property.ShouldSerialize = property.Name == "required" ? (_, value) => value is false : (_, value) => value is true;
                else if (property.PropertyType == typeof(int) && property.Name != "startLine") property.ShouldSerialize = (_, value) => value is int number && number != 0;
            }
        }
    }
}
