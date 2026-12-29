namespace Test.Shared.Core
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Text.Json;
    using System.Text.Json.Nodes;
    using System.Text.Json.Serialization.Metadata;
    using System.Threading;
    using System.Threading.Tasks;
    using Touchstone.Core;
    using Waffle;
    using Waffle.Cases;
    using Waffle.Exceptions;
    using Waffle.Generators;
    using Waffle.Serialization;
    using Waffle.Suites;

    /// <summary>
    /// The fields of a suite file: unknown, doubled and missing ones are refused, and the loader, the schema and the document
    /// name the same fields.
    /// </summary>
    public static class SuiteFieldTests
    {
        private const string _Suite = "Suites-Fields";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            string? repo = RepoPaths.FindRoot() == null ? "needs the repository" : null;
            return new TestSuiteDescriptor(_Suite, "Fields of suite files", new List<TestCaseDescriptor>
            {
                Misspelled("Requires", "\"requires\":", "\"require\":", "$.templates[0].require is not a known field; the nearest one is 'requires'", "$.templates[0].requires is required"),
                Misspelled("LetterCase", "\"requires\":", "\"Requires\":", "$.templates[0].Requires is not a known field; the nearest one is 'requires'"),
                Misspelled("Condition", "\"value\":", "\"whenLastResult\": \"x\", \"value\":", "$.templates[0].graders[0].checks[0].whenLastResult is not a known field; the nearest one is 'whenLastResultOf'"),
                Misspelled("Failed", "\"value\":", "\"faild\": true, \"value\":", "checks[0].faild is not a known field; the nearest one is 'failed'"),
                Misspelled("Swapped", "\"value\":", "\"trun\": 0, \"value\":", "checks[0].trun is not a known field; the nearest one is 'turn'"),
                Misspelled("Paraphrase", "\"reference\":", "\"paraphrase\": [], \"reference\":", "$.templates[0].paraphrase is not a known field; the nearest one is 'paraphrases'"),
                Misspelled("TopLevel", "\"version\":", "\"bogusField\": 1, \"version\":", "$.bogusField is not a known field; the fields here are $schema, schemaVersion, id, version, dimension, description, templates"),
                Misspelled("Parameter", "\"pick\":", "\"mni\": 1, \"pick\":", "$.templates[0].parameters.color.mni is not a known field; the nearest one is 'min'"),
                Misspelled("Twice", "\"version\": 1,", "\"version\": 1, \"version\": 2,", "$.version is given twice"),
                Misspelled("NullIsMissing", "\"requires\": [ \"text\" ]", "\"requires\": null", "$.templates[0].requires is required"),
                Misspelled("SchemaVersion", "\"schemaVersion\": 1,", "", "$.schemaVersion is required"),
                Misspelled("Kind", "\"kind\": \"standard\",", "", "$.templates[0].kind is required"),
                Case("AllAtOnce", "Every mistake of a file is named in one pass, with file and source", async ct =>
                {
                    string text = SuiteValidationTests.ValidSuite.Replace("\"requires\":", "\"require\":").Replace("\"value\":", "\"valeu\":").Replace("\"version\":", "\"verison\":");
                    string message = await RefusedAsync(text, ct).ConfigureAwait(false);
                    foreach (string part in new string[] { "$.verison", "$.templates[0].require ", "checks[0].valeu", "memory: writing/custom.json" }) CoreAssert.True(message.Contains(part, StringComparison.Ordinal), part + " in: " + message);
                }),
                Case("FreeNames", "Names that the author chooses are not fields", ct =>
                {
                    string text = SuiteValidationTests.ValidSuite.Replace("\"reference\":", "\"hints\": { \"anything\": \"x\" }, \"options\": { \"any\": { \"thing\": 1 } }, \"reference\":").Replace("\"schemaVersion\":", "\"$schema\": \"x.json\", \"schemaVersion\":");
                    CoreAssert.Equal(0, Parse(text).Count, "errors: " + String.Join("; ", Parse(text)));
                    return Task.CompletedTask;
                }),
                Case("GeneratedTemplate", "A generated template is checked too", ct =>
                {
                    List<string> errors = Parse("{\"schemaVersion\":1,\"id\":\"m\",\"version\":1,\"dimension\":\"ambiguity\",\"templates\":[{\"id\":\"ambiguity.m\",\"subDimension\":\"ambiguity.clear\",\"kind\":\"control\",\"requires\":[],\"generator\":\"ambiguity.clear\",\"option\":{}}]}");
                    CoreAssert.True(errors.Count == 1 && errors[0].Contains("'options'", StringComparison.Ordinal), String.Join("; ", errors));
                    return Task.CompletedTask;
                }),
                Case("BuiltIn", "The built-in suites have only known fields and options", async ct =>
                {
                    SuiteValidationResult result = await new WaffleEvaluator().ValidateSuitesAsync(null, ct).ConfigureAwait(false);
                    CoreAssert.True(result.Valid, String.Join("; ", result.Errors));
                    CoreAssert.True(!result.Warnings.Any(w => w.Contains("does not read", StringComparison.Ordinal)), String.Join("; ", result.Warnings));
                }),
                Case("Options", "Validation warns about an option that the generator never reads", async ct =>
                {
                    const string text = "{\"schemaVersion\":1,\"id\":\"m\",\"version\":1,\"dimension\":\"reasoning\",\"templates\":[{\"id\":\"reasoning.m.grid\",\"subDimension\":\"reasoning.deduction\",\"kind\":\"standard\",\"requires\":[\"text\"],\"generator\":\"reasoningDeductionGrid\",\"options\":{\"OPTION\":[3]}}]}";
                    SuiteValidationResult bad = await new WaffleEvaluator().ValidateSuiteSourceAsync(new InMemorySuiteSource().Add("a.json", text.Replace("OPTION", "size")), ct).ConfigureAwait(false);
                    CoreAssert.True(bad.Valid && bad.Warnings.Any(w => w.Contains("does not read the option 'size'; the nearest one is 'sizes'", StringComparison.Ordinal)), String.Join("; ", bad.Warnings.Concat(bad.Errors)));
                    SuiteValidationResult good = await new WaffleEvaluator().ValidateSuiteSourceAsync(new InMemorySuiteSource().Add("a.json", text.Replace("OPTION", "sizes")), ct).ConfigureAwait(false);
                    CoreAssert.True(!good.Warnings.Any(w => w.Contains("does not read", StringComparison.Ordinal)), String.Join("; ", good.Warnings));
                }),
                Case("SchemaFields", "The loader takes every field of the schema and refuses every other one", ct =>
                {
                    JsonElement schema = Schema();
                    JsonNode whole = Sample(schema, schema)!;
                    CoreAssert.Equal("", String.Join("; ", Parse(whole.ToJsonString())), "a file with every field of the schema");
                    int required = 0;
                    int unknown = 0;
                    Visit(schema, schema, whole, "$", (definition, node, path) =>
                    {
                        List<string> fields = definition.GetProperty("properties").EnumerateObject().Select(p => p.Name).ToList();
                        foreach (string field in fields)
                        {
                            JsonNode? value = node[field];
                            node.Remove(field);
                            List<string> errors = Parse(whole.ToJsonString());
                            bool needed = Required(definition).Contains(field);
                            CoreAssert.Equal(needed, errors.Any(e => e.Contains(path + "." + field + " is required", StringComparison.Ordinal)), path + "." + field + " required, errors: " + String.Join("; ", errors));
                            if (needed) required++;
                            string misspelled = field.Substring(0, field.Length - 1);
                            if (!fields.Contains(misspelled))
                            {
                                node[misspelled] = "x";
                                errors = Parse(whole.ToJsonString());
                                CoreAssert.True(errors.Any(e => e.Contains(path + "." + misspelled + " is not a known field", StringComparison.Ordinal)), path + "." + misspelled + ": " + String.Join("; ", errors));
                                node.Remove(misspelled);
                                unknown++;
                            }
                            node[field] = value;
                        }
                    }, ct);
                    CoreAssert.True(required >= 20 && unknown > 90, required + " required and " + unknown + " unknown fields tried");
                    return Task.CompletedTask;
                }, repo),
                Case("SchemaComplete", "The schema has every field that the loader takes", ct =>
                {
                    JsonElement schema = Schema();
                    JsonElement parts = schema.GetProperty("$defs");
                    JsonElement template = parts.GetProperty("template").GetProperty("properties");
                    Same(ChangesSchema(), typeof(SuiteChanges), "$schema");
                    Same(schema, typeof(SuiteFile), "$schema");
                    Same(parts.GetProperty("template"), typeof(CaseTemplate));
                    Same(parts.GetProperty("turn"), typeof(TemplateTurn));
                    Same(parts.GetProperty("session"), typeof(TemplateSession));
                    Same(parts.GetProperty("case"), typeof(TemplateCase));
                    Same(parts.GetProperty("toolAction"), typeof(ToolAction));
                    Same(parts.GetProperty("toolRule"), typeof(ToolRule));
                    Same(template.GetProperty("parameters").GetProperty("additionalProperties"), typeof(ParameterSpec));
                    Same(parts.GetProperty("tools"), typeof(TemplateTools));
                    Same(parts.GetProperty("toolCall"), typeof(ToolCallPlan));
                    Same(parts.GetProperty("toolDefinition"), typeof(ToolDefinition));
                    Same(parts.GetProperty("scripted"), typeof(ScriptedToolResult));
                    Same(parts.GetProperty("grader"), typeof(GraderSpec));
                    Same(parts.GetProperty("check"), typeof(CheckSpec));
                    Same(parts.GetProperty("seededItem"), typeof(SeededItem));
                    Same(parts.GetProperty("seededLocation"), typeof(SeededLocation));
                    Same(parts.GetProperty("review"), typeof(ReviewSpec));
                    return Task.CompletedTask;
                }, repo),
                Case("Document", "docs/CASE_FORMAT.md names the fields of the schema and which are required", ct =>
                {
                    JsonElement schema = Schema();
                    JsonElement parts = schema.GetProperty("$defs");
                    string document = File.ReadAllText(Path.Combine(RepoPaths.FindRoot()!, "docs", "CASE_FORMAT.md"));
                    Table(document, "## Suite file", schema, true);
                    Table(document, "## Template", parts.GetProperty("template"), true);
                    Table(document, "## Turns", parts.GetProperty("turn"), true);
                    Table(document, "### Sessions", parts.GetProperty("session"), true);
                    Table(document, "## Own cases", parts.GetProperty("case"), true);
                    Table(document, "## Changes of built-in tests", ChangesSchema(), true);
                    Table(document, "standard behavior. Only subjects with simulated tools can run a case with actions.", parts.GetProperty("toolAction"), true);
                    Table(document, "A rule of a `check`:", parts.GetProperty("toolRule"), true);
                    Table(document, "## Tool environment", parts.GetProperty("tools"), false);
                    Table(document, "A scripted result:", parts.GetProperty("scripted"), true);
                    foreach (string part in new string[] { "check", "grader", "review", "seededItem", "seededLocation", "toolDefinition" })
                    {
                        foreach (JsonProperty p in parts.GetProperty(part).GetProperty("properties").EnumerateObject())
                            CoreAssert.True(document.Contains("`" + p.Name + "`", StringComparison.Ordinal) || document.Contains("`args.", StringComparison.Ordinal) && p.Name == "args", part + "." + p.Name + " is in the document");
                    }
                    return Task.CompletedTask;
                }, repo)
            });
        }

        private static TestCaseDescriptor Misspelled(string id, string from, string to, params string[] expected)
        {
            return Case("Refuses" + id, "Refused: " + expected[0], async ct =>
            {
                string message = await RefusedAsync(SuiteValidationTests.ValidSuite.Replace(from, to), ct).ConfigureAwait(false);
                foreach (string part in expected) CoreAssert.True(message.Contains(part, StringComparison.Ordinal), "'" + part + "' in: " + message);
            });
        }

        private static async Task<string> RefusedAsync(string text, CancellationToken token)
        {
            EvaluationRequest request = new EvaluationRequest { IncludeBuiltInSuites = false };
            request.SuiteSources.Add(new InMemorySuiteSource().Add("writing/custom.json", text));
            try
            {
                await SuiteValidationTests.Evaluator().LoadSuitesAsync(request, token).ConfigureAwait(false);
            }
            catch (SuiteValidationException ex)
            {
                return ex.Message;
            }
            throw new InvalidOperationException("The suite was accepted: " + text);
        }

        private static List<string> Parse(string text)
        {
            List<string> errors = new List<string>();
            SuiteLoader.ParseSource("memory", new List<SuiteDocument> { new SuiteDocument { Path = "a.json", Content = text, Source = "memory" } }, new LoadedSuites(), new Dictionary<string, List<string>>(), errors);
            return errors;
        }

        private static JsonElement Schema()
        {
            using (JsonDocument doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(RepoPaths.FindRoot()!, "schemas", "waffle-suite-1.0.schema.json")))) return doc.RootElement.Clone();
        }

        private static JsonElement ChangesSchema()
        {
            using (JsonDocument doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(RepoPaths.FindRoot()!, "schemas", "waffle-suite-changes-1.0.schema.json")))) return doc.RootElement.Clone();
        }

        private static JsonElement Resolve(JsonElement root, JsonElement schema)
        {
            JsonElement reference;
            return schema.TryGetProperty("$ref", out reference) ? root.GetProperty("$defs").GetProperty(reference.GetString()!.Substring("#/$defs/".Length)) : schema;
        }

        private static List<string> Required(JsonElement definition)
        {
            JsonElement names;
            return definition.TryGetProperty("required", out names) ? names.EnumerateArray().Select(n => n.GetString()!).ToList() : new List<string>();
        }

        // A value that a schema accepts, with every field it knows.
        private static JsonNode? Sample(JsonElement root, JsonElement schema)
        {
            schema = Resolve(root, schema);
            JsonElement el;
            if (schema.TryGetProperty("const", out el)) return JsonNode.Parse(el.GetRawText());
            if (schema.TryGetProperty("enum", out el)) return JsonNode.Parse(el[0].GetRawText());
            switch (schema.GetProperty("type").GetString())
            {
                case "string": return JsonValue.Create("x");
                case "boolean": return JsonValue.Create(true);
                case "array": return new JsonArray(Sample(root, schema.GetProperty("items")));
                case "object":
                    JsonObject ret = new JsonObject();
                    if (schema.TryGetProperty("properties", out el))
                    {
                        foreach (JsonProperty p in el.EnumerateObject()) ret[p.Name] = Sample(root, p.Value);
                    }
                    else if (schema.TryGetProperty("additionalProperties", out el)) ret["own"] = Sample(root, el);
                    return ret;
                default: return JsonValue.Create(1);
            }
        }

        private static void Visit(JsonElement root, JsonElement schema, JsonNode? node, string path, Action<JsonElement, JsonObject, string> each, CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            schema = Resolve(root, schema);
            JsonElement el;
            if (node is JsonArray array)
            {
                Visit(root, schema.GetProperty("items"), array[0], path + "[0]", each, token);
            }
            else if (node is JsonObject obj && schema.TryGetProperty("properties", out el))
            {
                each(schema, obj, path);
                foreach (JsonProperty p in el.EnumerateObject()) Visit(root, p.Value, obj[p.Name], path + "." + p.Name, each, token);
            }
            else if (node is JsonObject map && schema.TryGetProperty("additionalProperties", out el)) Visit(root, el, map["own"], path + ".own", each, token);
        }

        private static void Same(JsonElement definition, Type type, params string[] besides)
        {
            JsonTypeInfo info = WaffleJsonContext.Default.GetTypeInfo(type) ?? throw new InvalidOperationException(type.Name + " is not in the JSON context.");
            string loader = String.Join(", ", info.Properties.Where(p => p.Set != null).Select(p => p.Name).Concat(besides).OrderBy(n => n, StringComparer.Ordinal));
            CoreAssert.Equal(loader, String.Join(", ", definition.GetProperty("properties").EnumerateObject().Select(p => p.Name).OrderBy(n => n, StringComparer.Ordinal)), type.Name);
            CoreAssert.True(!definition.GetProperty("additionalProperties").GetBoolean(), type.Name + " refuses other fields");
        }

        private static void Table(string document, string after, JsonElement definition, bool withRequired)
        {
            int start = document.IndexOf("\n" + after + "\n", StringComparison.Ordinal);
            CoreAssert.True(start >= 0, "the document has " + after);
            List<string> rows = document.Substring(document.IndexOf("\n| Field |", start, StringComparison.Ordinal) + 1).Split('\n').Skip(2).TakeWhile(l => l.StartsWith('|')).ToList();
            List<string> names = rows.Select(r => r.Split('`')[1]).ToList();
            CoreAssert.Equal(String.Join(", ", definition.GetProperty("properties").EnumerateObject().Select(p => p.Name).OrderBy(n => n, StringComparer.Ordinal)), String.Join(", ", names.OrderBy(n => n, StringComparer.Ordinal)), after);
            if (!withRequired) return;
            List<string> marked = rows.Where(r => r.Split('|')[2].Trim() == "yes").Select(r => r.Split('`')[1]).ToList();
            CoreAssert.Equal(String.Join(", ", Required(definition).OrderBy(n => n, StringComparer.Ordinal)), String.Join(", ", marked.OrderBy(n => n, StringComparer.Ordinal)), "required in " + after);
        }

        private static TestCaseDescriptor Case(string id, string name, Func<CancellationToken, Task> run, string? skip = null)
        {
            return new TestCaseDescriptor(_Suite, id, name, run, null, skip);
        }
    }
}
