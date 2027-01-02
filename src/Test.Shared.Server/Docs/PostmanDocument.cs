namespace Test.Shared.Server.Docs
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;
    using System.Text.Encodings.Web;
    using System.Text.Json;
    using System.Text.Json.Nodes;
    using System.Text.RegularExpressions;
    using Waffle.Server.Mcp;

    /// <summary>
    /// Writes <c>Waffle.postman_collection.json</c> from the list of requests.
    /// </summary>
    internal sealed class PostmanDocument
    {
        /// <summary>Address of the format.</summary>
        public const string Schema = "https://schema.getpostman.com/json/collection/v2.1.0/collection.json";

        private static readonly JsonSerializerOptions _Indented = new JsonSerializerOptions { WriteIndented = true, NewLine = "\n", Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

        /// <summary>Variables with their first value and description. Those without a value are filled by scripts, or are secret.</summary>
        public static IReadOnlyList<string[]> Variables { get; } = new List<string[]>
        {
            new string[] { "baseUrl", "http://127.0.0.1:8840", "Address of the server, without a slash at the end." },
            new string[] { "dashboardUrl", "http://127.0.0.1:8841", "Address of the dashboard. No request uses it; it is here to copy." },
            new string[] { "email", "admin@waffle", "Your email address. The value is the default of a new server." },
            new string[] { "password", "password", "Your password. The value is the default of a new server." },
            new string[] { "modelProvider", "openai", "Protocol of the model endpoint: openai, anthropic or gemini." },
            new string[] { "modelEndpoint", "http://127.0.0.1:11434/v1", "Base URL of the model to evaluate. The value is a local Ollama." },
            new string[] { "modelName", "llama3.2", "Name of the model at the endpoint." },
            new string[] { "modelKey", "", "Key of the endpoint. Secret. Leave it empty when the endpoint needs none." },
            new string[] { "judgeModel", "", "Model of the judge at the same endpoint. Empty uses modelName." },
            new string[] { "selection", "ambiguity", "Dimension that the example runs evaluate." },
            new string[] { "maxTokens", "50000", "Largest number of tokens an example run may use." },
            new string[] { "pageSize", "5", "Records in one page of a list, 1 to 1000. MCP tools allow at most 100." },
            new string[] { "skip", "0", "Records to leave out at the start of a list." },
            new string[] { "allowRestart", "false", "Set it to true to let the request in the folder Restart stop the server." },
            new string[] { "sessionToken", "", "Token of your session. Saved by Sign in. Secret." },
            new string[] { "accessKey", "", "Access key of a credential. Saved by Create a credential." },
            new string[] { "secretKey", "", "Secret key of a credential. Saved by Create a credential. Secret." },
            new string[] { "userToken", "", "Session of the user that the folder Users creates. Secret." },
            new string[] { "userEmail", "", "Address of the user that the folder Users creates." },
            new string[] { "userPassword", "", "Password of that user, made by a script. Secret." },
            new string[] { "newPassword", "", "Second password of that user, made by a script. Secret." },
            new string[] { "enrollmentToken", "", "Token to enroll a runner. Saved by Create an enrollment token. Secret." },
            new string[] { "runnerCredential", "", "Credential of the runner that the folder Runners enrolls. Secret." },
            new string[] { "continuationToken", "", "Token for the next page, saved by every list." },
            new string[] { "idempotencyKey", "", "Name of one attempt to start a run, made by a script." },
            new string[] { "tenantId", "", "Your tenant." },
            new string[] { "otherTenantId", "", "Tenant that the folder Tenants creates." },
            new string[] { "userId", "", "A user. Yours after Sign in." },
            new string[] { "credentialId", "", "A credential." },
            new string[] { "auditEventId", "", "An audit event." },
            new string[] { "secretId", "", "Stored key of the model." },
            new string[] { "subjectId", "", "Model that the runs evaluate." },
            new string[] { "judgeSubjectId", "", "Model that the judge uses." },
            new string[] { "judgeId", "", "A judge." },
            new string[] { "templateId", "", "A case template." },
            new string[] { "suiteId", "", "A stored suite." },
            new string[] { "testSuiteId", "", "A stored suite for the requests that change tests." },
            new string[] { "testId", "", "A test in that suite." },
            new string[] { "suiteHash", "", "Hash of that suite, as it was last read." },
            new string[] { "builtInSuiteId", "", "The suite that ships with Waffle." },
            new string[] { "builtInTestId", "", "A test in it." },
            new string[] { "testHash", "", "Hash of that test, as it was last read." },
            new string[] { "changesHash", "", "Hash of all changes of a tenant, as it was last read." },
            new string[] { "packHash", "", "Hash of the pack, as it was last read." },
            new string[] { "packTaskId", "", "Task that was added to the pack." },
            new string[] { "packCopyId", "", "Copy of that task." },
            new string[] { "packId", "", "A stored pack." },
            new string[] { "fileId", "", "A file of the suite or pack read last." },
            new string[] { "profileId", "", "A run profile." },
            new string[] { "runId", "", "Run that the folders Results and Trace read." },
            new string[] { "importedRunId", "", "Run of the imported example report." },
            new string[] { "controlRunId", "", "Slow run of the folder Control." },
            new string[] { "measuredRunId", "", "Run that measured the model's speed." },
            new string[] { "copyRunId", "", "Copy of a run." },
            new string[] { "judgedRunId", "", "Run whose cases a judge graded." },
            new string[] { "replayRunId", "", "Run that judged stored conversations again." },
            new string[] { "caseId", "", "A case of the run." },
            new string[] { "trialId", "", "A trial of the run." },
            new string[] { "turnId", "", "A turn of a conversation." },
            new string[] { "requestId", "", "A recorded model request." },
            new string[] { "payloadId", "", "Captured content." },
            new string[] { "baselineId", "", "A baseline." },
            new string[] { "comparisonId", "", "A comparison." },
            new string[] { "spareComparisonId", "", "Comparison that is created to be deleted." },
            new string[] { "jobId", "", "Import or export job started last." },
            new string[] { "runnerId", "", "Runner that the folder Runners enrolls." },
            new string[] { "historyId", "", "A recorded request to the server." },
            new string[] { "createdId", "", "Record made by the last create request of a folder. Only these records are deleted." },
            new string[] { "mcpSessionId", "", "MCP session, saved by Open a session." },
            new string[] { "mcpRunId", "", "Run started through MCP." },
            new string[] { "mcpTestId", "", "Test made through MCP." },
            new string[] { "mcpTestHash", "", "Hash of that test, as it was last read." },
            new string[] { "mcpPackId", "", "Pack made through MCP." },
            new string[] { "mcpSecretId", "", "Secret made through MCP." },
            new string[] { "mcpSubjectId", "", "Model added through MCP." },
            new string[] { "mcpJudgeId", "", "Judge made through MCP." },
            new string[] { "mcpEnrollmentToken", "", "Token to enroll a runner, made through MCP. Secret." },
            new string[] { "mcpSuiteId", "", "Suite made through MCP." },
            new string[] { "mcpFileId", "", "File of a suite." },
            new string[] { "mcpProfileId", "", "Profile made through MCP." },
            new string[] { "mcpChangesHash", "", "State of the changed tests." },
            new string[] { "mcpCopyId", "", "Run repeated through MCP." },
            new string[] { "mcpBaselineId", "", "Baseline made through MCP." },
            new string[] { "mcpJobId", "", "Import started through MCP." },
            new string[] { "mcpExportId", "", "Export started through MCP." },
            new string[] { "mcpTenantId", "", "Tenant made through MCP." },
            new string[] { "mcpUserId", "", "User made through MCP." },
            new string[] { "mcpCredentialId", "", "Access key made through MCP." },
            new string[] { "mcpSecretKey", "", "Secret key of the access key made through MCP. Secret." },
            new string[] { "mcpPackHash", "", "Hash of that pack, as it was last read." },
            new string[] { "mcpTaskId", "", "Task made through MCP." },
            new string[] { "mcpSuiteHash", "", "Hash of the suite of that test, as it was last read." },
            new string[] { "mcpComparisonId", "", "Comparison made through MCP." }
        };

        /// <summary>Variables that a script sets for one request only.</summary>
        public static IReadOnlyList<string> Local { get; } = new List<string> { "modelKeyOrNone", "requestIdOrNone", "payloadIdOrNone", "runnerIdOrNone", "judgedRunIdOrNone" };

        private readonly RestDocument _Rest;

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="rest">Writer of the route descriptions.</param>
        public PostmanDocument(RestDocument rest)
        {
            ArgumentNullException.ThrowIfNull(rest);
            _Rest = rest;
        }

        /// <summary>
        /// Write the collection.
        /// </summary>
        /// <param name="steps">Requests in order.</param>
        /// <param name="report">Report for the import requests, as JSON.</param>
        /// <returns>JSON.</returns>
        public string Render(IReadOnlyList<ApiStep> steps, string report)
        {
            ArgumentNullException.ThrowIfNull(steps);
            ArgumentException.ThrowIfNullOrWhiteSpace(report);
            JsonArray items = new JsonArray();
            Dictionary<string, JsonArray> folders = new Dictionary<string, JsonArray>();
            foreach (ApiStep step in steps) Folder(items, folders, step.Folder).Add((JsonNode)Item(step, report));
            JsonObject ret = new JsonObject
            {
                ["info"] = new JsonObject { ["_postman_id"] = "0a1f6c3e-5d0b-4b58-9d6c-3f4b7a2e9c10", ["name"] = "Waffle", ["description"] = _About.Replace("\r\n", "\n", StringComparison.Ordinal), ["schema"] = Schema },
                ["item"] = items,
                ["auth"] = Auth("bearer", "sessionToken"),
                ["event"] = new JsonArray(Script("prerequest", _Before.Replace("\r\n", "\n", StringComparison.Ordinal))),
                ["variable"] = new JsonArray(Variables.Select(v => (JsonNode)new JsonObject { ["key"] = v[0], ["value"] = v[1], ["type"] = "string", ["description"] = v[2] }).ToArray())
            };
            return ret.ToJsonString(_Indented).Replace("\r\n", "\n", StringComparison.Ordinal) + "\n";
        }

        /// <summary>
        /// Read the report back out of a collection.
        /// </summary>
        /// <param name="collection">Collection.</param>
        /// <returns>JSON of the report.</returns>
        public static string Report(string collection)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(collection);
            JsonElement start = JsonDocument.Parse(collection).RootElement.GetProperty("item").EnumerateArray().First(i => i.GetProperty("name").GetString() == ApiStory.Start);
            JsonElement import = start.GetProperty("item").EnumerateArray().First(i => i.GetProperty("name").GetString()!.Contains("Import", StringComparison.Ordinal));
            return import.GetProperty("request").GetProperty("body").GetProperty("raw").GetString()!;
        }

        private static JsonArray Folder(JsonArray items, Dictionary<string, JsonArray> folders, string path)
        {
            if (folders.TryGetValue(path, out JsonArray? found)) return found;
            int slash = path.LastIndexOf('/');
            JsonArray parent = slash < 0 ? items : Folder(items, folders, path.Substring(0, slash));
            JsonArray ret = new JsonArray();
            parent.Add((JsonNode)new JsonObject { ["name"] = path.Substring(slash + 1), ["description"] = ApiStory.Folders[path], ["item"] = ret });
            folders[path] = ret;
            return ret;
        }

        private JsonObject Item(ApiStep step, string report)
        {
            JsonObject request = new JsonObject { ["method"] = step.Method };
            if (step.Auth != "session") request["auth"] = step.Auth == "user" ? Auth("bearer", "userToken") : new JsonObject { ["type"] = "noauth" };
            JsonArray headers = new JsonArray(StoryPlayer.Headers(step).Where(h => h.Key != "Authorization").Select(h => (JsonNode)new JsonObject { ["key"] = h.Key, ["value"] = h.Value }).ToArray());
            if (step.Body != null) headers.Add((JsonNode)new JsonObject { ["key"] = "Content-Type", ["value"] = "application/json" });
            if (step.File != null) headers.Add((JsonNode)new JsonObject { ["key"] = "Content-Type", ["value"] = step.Route!.BodyMediaType });
            request["header"] = headers;
            if (step.Body != null)
            {
                string raw = step.Body == "\"{{exampleReport}}\"" ? report : Pretty(step.Body.Replace("\"{{exampleReport}}\"", report, StringComparison.Ordinal));
                request["body"] = new JsonObject { ["mode"] = "raw", ["raw"] = raw, ["options"] = new JsonObject { ["raw"] = new JsonObject { ["language"] = "json" } } };
            }
            if (step.File != null) request["body"] = new JsonObject { ["mode"] = "file", ["file"] = new JsonObject { ["src"] = step.File } };
            request["url"] = Url(step.Url);
            request["description"] = Describe(step);
            JsonArray events = new JsonArray(Script("test", Tests(step)));
            string before = Before(step);
            if (before.Length > 0) events.Insert(0, Script("prerequest", before));
            return new JsonObject { ["name"] = step.Name, ["event"] = events, ["request"] = request, ["response"] = new JsonArray() };
        }

        private string Describe(ApiStep step)
        {
            string text = step.Tool != null ? "Calls the tool `" + step.Tool.Name + "`.\n\n" + McpDocument.Describe(step.Tool) : step.Route != null ? _Rest.Describe(step.Route, false) : "One message of the Model Context Protocol. `MCP_API.md` explains it.\n\nRole: `viewer`.\n";
            return (step.Note.Length > 0 ? step.Note + "\n\n" : "") + text.TrimEnd();
        }

        private static JsonObject Auth(string type, string variable)
        {
            return new JsonObject { ["type"] = type, [type] = new JsonArray(new JsonObject { ["key"] = "token", ["value"] = "{{" + variable + "}}", ["type"] = "string" }) };
        }

        private static JsonNode Script(string listen, string text)
        {
            return new JsonObject { ["listen"] = listen, ["script"] = new JsonObject { ["type"] = "text/javascript", ["exec"] = new JsonArray(text.TrimEnd().Split('\n').Select(l => (JsonNode)JsonValue.Create(l)!).ToArray()) } };
        }

        private static JsonObject Url(string url)
        {
            string[] parts = url.Split('?');
            JsonObject ret = new JsonObject { ["raw"] = "{{baseUrl}}" + url, ["host"] = new JsonArray("{{baseUrl}}"), ["path"] = new JsonArray(parts[0].Trim('/').Split('/').Select(p => (JsonNode)JsonValue.Create(p)!).ToArray()) };
            if (parts.Length > 1) ret["query"] = new JsonArray(parts[1].Split('&').Select(q => q.Split('=')).Select(q => (JsonNode)new JsonObject { ["key"] = q[0], ["value"] = Uri.UnescapeDataString(q[1]) }).ToArray());
            return ret;
        }

        private static string Pretty(string body)
        {
            // Variables that stand for numbers are not JSON, so they become text while the body is indented.
            string marked = Regex.Replace(body, "(?<![\"\\w-])\\{\\{(\\w+)\\}\\}(?!\")", "\"@@$1@@\"");
            return Regex.Replace(ExampleText.Indent(marked), "\"@@(\\w+)@@\"", "{{$1}}");
        }

        private static string Before(ApiStep step)
        {
            StringBuilder ret = new StringBuilder();
            if (step.Guarded) ret.Append("if (pm.variables.get(\"allowRestart\") !== \"true\") {\n    console.log(\"Skipped. Set the variable allowRestart to true to stop the server.\");\n    pm.execution.skipRequest();\n}\n");
            foreach (string name in step.Needs) ret.Append("if (!pm.variables.get(\"" + name + "\")) pm.collectionVariables.set(\"" + name + "\", \"none\");\n");
            if (step.Route?.Path == "/api/v1/users" && step.Method == "POST" && step.Name == "Create a user") ret.Append("pm.collectionVariables.set(\"userEmail\", \"user-\" + Date.now() + \"@waffle.example\");\n");
            if (step.Body != null && step.Body.Contains("{{idempotencyKey}}", StringComparison.Ordinal)) ret.Append("pm.collectionVariables.set(\"idempotencyKey\", pm.variables.replaceIn(\"{{$guid}}\"));\n");
            foreach (string name in new string[] { "requestId", "payloadId", "runnerId", "judgedRunId" })
            {
                if (step.Body != null && step.Body.Contains("{{" + name + "OrNone}}", StringComparison.Ordinal)) ret.Append("pm.variables.set(\"" + name + "OrNone\", pm.variables.get(\"" + name + "\") || \"none\");\n");
            }
            return ret.ToString();
        }

        private static string Tests(ApiStep step)
        {
            StringBuilder ret = new StringBuilder();
            string statuses = "[" + String.Join(", ", step.Statuses) + "]";
            string first = step.Statuses[0].ToString(System.Globalization.CultureInfo.InvariantCulture);
            if (step.Needs.Count > 0)
            {
                ret.Append("// The script before the request puts the word none into an empty " + String.Join(" or ", step.Needs) + ". Then the server answers 404.\n");
                ret.Append("const expected = " + String.Join(" && ", step.Needs.Select(n => "pm.variables.get(\"" + n + "\") !== \"none\"")) + " ? " + statuses + " : [404];\n");
                ret.Append("pm.test(\"Status is \" + expected.join(\" or \"), () => pm.expect(pm.response.code).to.be.oneOf(expected));\n");
            }
            else if (step.Statuses.Count > 1)
            {
                ret.Append("pm.test(\"Status is " + String.Join(" or ", step.Statuses) + "\", () => pm.expect(pm.response.code).to.be.oneOf(" + statuses + "));\n");
            }
            else
            {
                ret.Append("pm.test(\"Status is " + first + "\", () => pm.response.to.have.status(" + first + "));\n");
            }
            if (step.Statuses.Count > 1 || step.Needs.Count > 0) ret.Append("if (pm.response.code >= 400) {\n    pm.test(\"The error has a code\", () => pm.expect(pm.response.json().code).to.be.a(\"string\"));\n    console.log(pm.response.json().code + \": \" + pm.response.json().message);\n}\n");
            bool json = step.Route == null ? step.Statuses[0] == 200 && step.Method == "POST" : step.Route.ResponseType != null;
            if (!json) return ret.ToString();
            ret.Append("\nif (pm.response.code < 300) {\n    const body = pm.response.json();\n");
            if (step.IsList) ret.Append("    pm.test(\"It is a page of a list\", () => {\n        pm.expect(body.objects).to.be.an(\"array\");\n        pm.expect(body.objects.length).to.be.at.most(body.maxResults);\n        pm.expect(body.endOfResults).to.equal(body.recordsRemaining === 0);\n    });\n");
            if (step.Route == null) ret.Append("    pm.test(\"No protocol error\", () => pm.expect(body.error).to.equal(undefined));\n");
            if (step.Tool != null)
            {
                List<string> codes = Regex.Matches(step.Note, "`(\\w+)`").Select(m => m.Groups[1].Value).Where(c => Waffle.Server.Core.Errors.ErrorCodes.Statuses.ContainsKey(c)).Distinct().ToList();
                ret.Append("    const result = body.result.structuredContent;\n");
                ret.Append(codes.Count < 1
                    ? "    pm.test(\"The tool succeeded\", () => pm.expect(body.result.isError, JSON.stringify(result)).to.not.equal(true));\n"
                    : "    pm.test(\"The tool succeeded or gave an expected error\", () => {\n        if (body.result.isError) pm.expect(result.code).to.be.oneOf([" + String.Join(", ", codes.Select(c => "\"" + c + "\"")) + "]);\n    });\n");
            }
            foreach (KeyValuePair<string, string> save in step.Saves)
            {
                string value = save.Value.StartsWith("header:", StringComparison.Ordinal) ? "pm.response.headers.get(\"" + save.Value.Substring(7) + "\")" : "body." + save.Value.Replace("[0]", "?.[0]", StringComparison.Ordinal).Replace("].", "]?.", StringComparison.Ordinal);
                if (save.Key == "continuationToken") ret.Append("    pm.collectionVariables.set(\"continuationToken\", " + value + " || \"\");\n");
                else ret.Append("    if (" + value + ") pm.collectionVariables.set(\"" + save.Key + "\", " + value + ");\n");
            }
            if (step.EndStates.Count > 0) ret.Append(Wait(step));
            if (step.Name.StartsWith("14.", StringComparison.Ordinal)) ret.Append("    pm.test(\"The example has scores\", () => pm.expect(body.overallScore).to.be.a(\"number\"));\n    if (pm.variables.get(\"runHasScores\") !== \"true\") pm.collectionVariables.set(\"runId\", body.id);\n");
            if (step.Name.StartsWith("6.", StringComparison.Ordinal)) ret.Append("    console.log(body.succeeded ? \"The model answered: \" + body.reply : \"The model did not answer: \" + body.errorMessage);\n");
            if (step.Name.StartsWith("7.", StringComparison.Ordinal)) ret.Append("    console.log(body.trials + \" trials, about \" + body.estimatedRequests + \" requests and \" + (body.estimatedInputTokens + body.estimatedOutputTokens) + \" tokens\");\n");
            if (step.Name.StartsWith("10.", StringComparison.Ordinal)) ret.Append("    body.objects.forEach(d => console.log(d.dimension + \": \" + d.score));\n    pm.collectionVariables.set(\"runHasScores\", String(body.objects.some(d => d.score !== null)));\n");
            ret.Append("}\n");
            string text = ret.ToString();
            return text.Contains("const body = pm.response.json();\n}\n", StringComparison.Ordinal) ? text.Replace("    const body = pm.response.json();\n", "    pm.test(\"The body is JSON\", () => pm.expect(pm.response.json()).to.be.an(\"object\"));\n", StringComparison.Ordinal) : text;
        }

        private static string Wait(ApiStep step)
        {
            string at = step.Tool == null ? "body" : "result";
            string text = "    // Send this request again every second until the state is final, for at most ten minutes.\n"
                + "    const ended = [" + String.Join(", ", step.EndStates.Select(s => "\"" + s + "\"")) + "];\n"
                + "    const tries = Number(pm.collectionVariables.get(\"tries\") || 0) + 1;\n"
                + "    if (!ended.includes(body.state) && tries < 600) {\n"
                + "        pm.collectionVariables.set(\"tries\", tries);\n"
                + "        setTimeout(() => {}, 1000);\n"
                + "        pm.execution.setNextRequest(pm.info.requestId);\n"
                + "    } else {\n"
                + "        pm.collectionVariables.unset(\"tries\");\n"
                + "        console.log(\"State: \" + body.state + \" \" + (body.errorMessage || body.incompleteReason || \"\"));\n"
                + "        pm.test(\"The state is final\", () => pm.expect(ended).to.include(body.state));\n"
                + "    }\n";
            // A tool that failed has no state to wait for.
            return step.Tool == null ? text : text.Replace("if (!ended", "if (!body.result.isError && !ended", StringComparison.Ordinal).Replace("pm.expect(ended).to.include(body.state)", "pm.expect(body.result.isError || ended.includes(result.state)).to.equal(true)", StringComparison.Ordinal).Replace("body.state", at + ".state", StringComparison.Ordinal);
        }

        private const string _About = @"Every route of the Waffle server and every tool of its MCP endpoint.

**To begin**, open the folder `Start here` and send its requests from top to bottom, or run the folder. It works on a new server without changes: the variables `email` and `password` hold the default sign-in `admin@waffle` and `password`. To evaluate your own model, set `modelEndpoint`, `modelName` and `modelKey` first. A run sends real requests to that model and can cost money.

**Variables** hold everything that differs between servers. Scripts save tokens and ids from the answers, so each request finds what the ones before it made. You can also put in an id by hand. Do not share the collection after use, because it then holds your session token.

**Lists** come in four forms: the first page, the next page with `continuationToken`, a filter in the query, and a filter in the body with `skip`.

**Deleting**: requests that delete use `createdId` or another variable that only holds records made by the collection. The request in `Restart` does nothing unless you set `allowRestart` to `true`.

`REST_API.md` and `MCP_API.md` in the same folder describe the routes and tools with examples. A test writes this file from the same source, so change it in `src/Test.Shared.Server/Docs` instead of here.";

        private const string _Before = @"// Values that some requests need and that must not be stored in the collection.
if (!pm.variables.get(""userPassword"")) pm.collectionVariables.set(""userPassword"", pm.variables.replaceIn(""{{$guid}}""));
if (!pm.variables.get(""newPassword"")) pm.collectionVariables.set(""newPassword"", pm.variables.replaceIn(""{{$guid}}""));
if (!pm.variables.get(""judgeModel"")) pm.variables.set(""judgeModel"", pm.variables.get(""modelName""));
pm.variables.set(""modelKeyOrNone"", pm.variables.get(""modelKey"") || ""none"");
";
    }
}
