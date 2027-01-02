namespace Test.Shared.Server
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Reflection;
    using System.Text.Json;
    using System.Text.Json.Serialization;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Test.Shared.Server.Docs;
    using Test.Shared.Server.Support;
    using Touchstone.Core;
    using Waffle.Server.Core.Models;
    using Waffle.Server.Core.Requests;
    using Waffle.Server.Core.Responses;
    using Waffle.Server.Http;
    using Waffle.Server.Mcp;

    /// <summary>
    /// <c>REST_API.md</c>, <c>MCP_API.md</c> and the Postman collection match the code, and every request in them works.
    /// With <c>WAFFLE_UPDATE_API_DOCS=1</c> the suite writes the three files.
    /// </summary>
    public static class DocumentTests
    {
        private const string _RestFile = "REST_API.md";
        private const string _McpFile = "MCP_API.md";
        private const string _PostmanFile = "Waffle.postman_collection.json";

        /// <summary>Variables that hold a secret and must be empty in the file.</summary>
        private static readonly string[] _Secret = new string[] { "sessionToken", "secretKey", "accessKey", "modelKey", "userToken", "userPassword", "newPassword", "enrollmentToken", "runnerCredential", "mcpSessionId", "mcpSecretKey", "mcpEnrollmentToken" };

        /// <summary>Variables the plan promises.</summary>
        private static readonly string[] _Promised = new string[]
        {
            "baseUrl", "dashboardUrl", "email", "password", "sessionToken", "accessKey", "secretKey", "tenantId", "userId", "credentialId", "subjectId", "judgeId", "secretId", "profileId", "suiteId", "packId", "runId", "caseId", "trialId",
            "requestId", "payloadId", "runnerId", "comparisonId", "jobId", "mcpSessionId", "pageSize", "skip", "idempotencyKey"
        };

        /// <summary>
        /// Build the suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            ApiSuite suite = new ApiSuite("ServerDocuments", "API documents", TestDatabaseEnum.Sqlite);
            suite.Settings["WAFFLE_REQUEST_HISTORY_ENABLED"] = "true";
            suite.Add("Requests", "Every request of the collection works on a server with a model", PlayAsync);
            suite.Add("NoModel", "The folder Start here works when no model answers", NoModelAsync);
            suite.Add("Rest", "REST_API.md matches the routes", (h, ct) => RestAsync());
            suite.Add("Mcp", "MCP_API.md matches the tools", (h, ct) => McpAsync());
            suite.Add("Postman", "The collection matches the routes and tools", (h, ct) => PostmanAsync());
            suite.Add("Coverage", "Every route and tool has a request", (h, ct) => CoverageAsync());
            suite.Add("Collection", "Every folder and request is described and tested, and no secret is in the file", (h, ct) => CollectionAsync());
            suite.Add("Fields", "Examples have the fields that the server returns now", (h, ct) => FieldsAsync());
            suite.Add("Detects", "A new route, a changed example and a missing example are noticed", (h, ct) => DetectsAsync());
            return suite.Build();
        }

        private static string Load(string file)
        {
            string path = Path.Combine((RepoPaths.FindRoot() ?? throw new InvalidOperationException("The repository was not found.")), file);
            CoreAssert.True(File.Exists(path), file + " is missing. Run this suite with WAFFLE_UPDATE_API_DOCS=1.");
            return File.ReadAllText(path).Replace("\r\n", "\n", StringComparison.Ordinal);
        }

        private static void Same(string expected, string actual, string file)
        {
            if (expected == actual) return;
            string[] a = expected.Split('\n');
            string[] b = actual.Split('\n');
            int line = Enumerable.Range(0, Math.Min(a.Length, b.Length)).FirstOrDefault(i => a[i] != b[i], Math.Min(a.Length, b.Length));
            throw new InvalidOperationException(file + " is out of date at line " + (line + 1) + ". Run this suite with WAFFLE_UPDATE_API_DOCS=1.\nIn the file: " + (line < b.Length ? b[line] : "(end)") + "\nFrom the code: " + (line < a.Length ? a[line] : "(end)"));
        }

        private static StoryPlayer Player(ServerHost host, string report, string endpoint)
        {
            Dictionary<string, string> variables = PostmanDocument.Variables.ToDictionary(v => v[0], v => v[1]);
            variables["userEmail"] = "user@waffle.example";
            variables["userPassword"] = Guid.NewGuid().ToString();
            variables["newPassword"] = Guid.NewGuid().ToString();
            variables["idempotencyKey"] = Guid.NewGuid().ToString();
            variables["modelEndpoint"] = endpoint;
            variables["modelName"] = "small-model";
            variables["judgeModel"] = "judge";
            variables["modelKey"] = ModelHost.Key;
            variables["exampleReport"] = report;
            StoryPlayer ret = new StoryPlayer(host.Server.BaseUrl, variables);
            ret.Files[ApiStory.SuiteZip] = ExampleModel.SuiteZip();
            ret.Files[ApiStory.PackZip] = ExampleModel.PackZip();
            return ret;
        }

        private static async Task PlayAsync(ServerHost host, CancellationToken ct)
        {
            bool update = Environment.GetEnvironmentVariable("WAFFLE_UPDATE_API_DOCS") == "1";
            string report = update ? JsonSerializer.Serialize(JsonDocument.Parse(await TestReports.SmallAsync().ConfigureAwait(false)).RootElement).Replace(Environment.MachineName, "workstation", StringComparison.OrdinalIgnoreCase) : PostmanDocument.Report(Load(_PostmanFile));
            using ModelHost model = await ExampleModel.StartAsync(ct).ConfigureAwait(false);
            StoryPlayer player = Player(host, report, model.Endpoint);
            List<ApiStep> steps = ApiStory.All();
            foreach (ApiStep step in steps)
            {
                if (step.Name == "Cancel a job") player.Variables["jobId"] = player.Variables["runningJobId"];
                if (step.Name == "Run a failed job again") player.Variables["jobId"] = player.Variables["failedJobId"];
                // A rank needs several models, more than one computer can evaluate in a test.
                if (step.Name == "Leaderboard") await RankedRuns.AddFiveAsync(host.Server.Services.Database, player.Variables["tenantId"], new DateTime(2026, 5, 1, 0, 0, 0, DateTimeKind.Utc), ct).ConfigureAwait(false);
                if (step.Folder == "Request history") await host.Server.Services.History.FlushAsync(ct).ConfigureAwait(false);
                await player.PlayAsync(step, ct).ConfigureAwait(false);
                if (step.Name.StartsWith("9.", StringComparison.Ordinal))
                {
                    ApiClient me = new ApiClient(host.Server.BaseUrl, player.Variables["sessionToken"]);
                    Run run = (await me.GetAsync("/api/v1/runs/" + player.Variables["runId"], ct).ConfigureAwait(false)).Expect(200).As<Run>();
                    CoreAssert.True(run.Complete && run.OverallScore > 0.9, "the first run is complete and has a score: " + run.State + " " + run.OverallScore);
                    Trial trial = (await me.GetAsync("/api/v1/runs/" + run.Id + "/trials?maxResults=1", ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<Trial>>().Objects[0];
                    List<string> jobs = await SampleTrace.StoreAsync(host, trial, ct).ConfigureAwait(false);
                    player.Variables["runningJobId"] = jobs[0];
                    player.Variables["failedJobId"] = jobs[1];
                }
            }
            foreach (string name in new string[] { "sessionToken", "secretKey", "userToken", "enrollmentToken", "runnerCredential", "mcpSecretKey", "mcpEnrollmentToken" })
            {
                string secret = player.Variables[name];
                CoreAssert.True(secret.Length > 5 && player.Examples.Values.All(e => !e.Request.Contains(secret, StringComparison.Ordinal) && !e.Response.Contains(secret, StringComparison.Ordinal)), "an example shows " + name);
            }
            if (!update) return;
            ContractFile contract = new ContractFile();
            RestDocument rest = new RestDocument(contract);
            string root = (RepoPaths.FindRoot() ?? throw new InvalidOperationException("The repository was not found."));
            await File.WriteAllTextAsync(Path.Combine(root, _RestFile), rest.Render(player.Examples), ct).ConfigureAwait(false);
            await File.WriteAllTextAsync(Path.Combine(root, _McpFile), McpDocument.Render(player.Examples), ct).ConfigureAwait(false);
            await File.WriteAllTextAsync(Path.Combine(root, _PostmanFile), new PostmanDocument(rest).Render(steps, report), ct).ConfigureAwait(false);
        }

        private static async Task NoModelAsync(ServerHost host, CancellationToken ct)
        {
            StoryPlayer player = Player(host, PostmanDocument.Report(Load(_PostmanFile)), "http://127.0.0.1:9/v1");
            foreach (ApiStep step in ApiStory.All().Where(s => s.Folder == ApiStory.Start)) await player.PlayAsync(step, ct).ConfigureAwait(false);
            CoreAssert.True(player.Variables["runId"].Length > 0 && player.Variables["importedRunId"].Length > 0 && player.Variables["runId"] != player.Variables["importedRunId"], "both runs exist");
        }

        private static Task RestAsync()
        {
            string file = Load(_RestFile);
            CoreAssert.True(file.Contains("\"credential\": \"<runnerCredential>\"", StringComparison.Ordinal), "the credential of a runner is not in the file");
            Same(new RestDocument(new ContractFile()).Render(RestDocument.Extract(file)), file, _RestFile);
            return Task.CompletedTask;
        }

        private static Task McpAsync()
        {
            string file = Load(_McpFile);
            Same(McpDocument.Render(McpDocument.Extract(file)), file, _McpFile);
            return Task.CompletedTask;
        }

        private static Task PostmanAsync()
        {
            string file = Load(_PostmanFile);
            Same(new PostmanDocument(new RestDocument(new ContractFile())).Render(ApiStory.All(), PostmanDocument.Report(file)), file, _PostmanFile);
            return Task.CompletedTask;
        }

        private static Task CoverageAsync()
        {
            // Read from the file, not from the list it was made from.
            List<JsonElement> requests = Requests(JsonDocument.Parse(Load(_PostmanFile)).RootElement).ToList();
            HashSet<string> routes = new HashSet<string>(requests.Select(r => ApiStep.RouteOf(r.GetProperty("request").GetProperty("method").GetString()!, Path_(r))).OfType<ApiRoute>().Select(ApiStep.Key));
            CoreAssert.Equal("", String.Join(", ", RouteTable.All.Select(ApiStep.Key).Where(k => !routes.Contains(k))), "routes without a request");
            string bodies = String.Join("\n", requests.Where(r => Path_(r) == "/mcp").Select(r => r.GetProperty("request").TryGetProperty("body", out JsonElement body) ? body.GetProperty("raw").GetString() : ""));
            CoreAssert.Equal("", String.Join(", ", McpToolTable.All.Where(t => !bodies.Contains("\"name\": \"" + t.Name + "\"", StringComparison.Ordinal)).Select(t => t.Name)), "tools without a request");
            foreach (ApiRoute list in RouteTable.All.Where(r => r.Method == "GET" && typeof(EnumerationQuery).IsAssignableFrom(r.QueryType) && RouteTable.All.Any(o => o.Path == r.Path + "/enumerate")))
            {
                List<string> urls = requests.Where(r => r.GetProperty("request").GetProperty("method").GetString() == "GET" && ApiStep.RouteOf("GET", Path_(r)) == list).Select(r => r.GetProperty("request").GetProperty("url").GetProperty("raw").GetString()!).ToList();
                CoreAssert.True(urls.Count >= 3 && urls.Any(u => u.Contains("continuationToken={{continuationToken}}", StringComparison.Ordinal)), "first, next and filtered page of " + list.Path);
            }
            return Task.CompletedTask;
        }

        private static string Path_(JsonElement item)
        {
            return item.GetProperty("request").GetProperty("url").GetProperty("raw").GetString()!.Replace("{{baseUrl}}", "", StringComparison.Ordinal);
        }

        private static IEnumerable<JsonElement> Requests(JsonElement folder)
        {
            return folder.GetProperty("item").EnumerateArray().SelectMany(i => i.TryGetProperty("item", out _) ? Requests(i) : new List<JsonElement> { i });
        }

        private static IEnumerable<JsonElement> Folders(JsonElement folder)
        {
            return folder.GetProperty("item").EnumerateArray().Where(i => i.TryGetProperty("item", out _)).SelectMany(i => Folders(i).Prepend(i));
        }

        private static Task CollectionAsync()
        {
            string file = Load(_PostmanFile);
            JsonElement root = JsonDocument.Parse(file).RootElement;
            CoreAssert.Equal(PostmanDocument.Schema, root.GetProperty("info").GetProperty("schema").GetString(), "format");
            CoreAssert.True(root.GetProperty("info").GetProperty("description").GetString()!.Length > 200, "the collection is described");
            foreach (JsonElement folder in Folders(root).Append(root))
            {
                string name = folder.TryGetProperty("name", out JsonElement n) ? n.GetString()! : "root";
                CoreAssert.True(name == "root" || folder.GetProperty("description").GetString()!.Length > 20, "folder " + name + " is described");
                List<string> names = folder.GetProperty("item").EnumerateArray().Select(i => i.GetProperty("name").GetString()!).ToList();
                CoreAssert.Equal(names.Count, names.Distinct().Count(), "names in the folder " + name);
            }
            Dictionary<string, string> variables = root.GetProperty("variable").EnumerateArray().ToDictionary(v => v.GetProperty("key").GetString()!, v => v.GetProperty("value").GetString()!);
            CoreAssert.True(root.GetProperty("variable").EnumerateArray().All(v => v.GetProperty("description").GetString()!.Length > 5), "every variable is described");
            CoreAssert.Equal("", String.Join(", ", _Promised.Where(p => !variables.ContainsKey(p))), "variables of the plan");
            CoreAssert.True(variables["email"] == "admin@waffle" && variables["password"] == "password", "default sign-in");
            CoreAssert.Equal("", String.Join(", ", _Secret.Where(s => variables[s].Length > 0)), "secrets in the file");
            CoreAssert.Equal("", String.Join(", ", variables.Where(v => v.Key.EndsWith("Id", StringComparison.Ordinal) && v.Value.Length > 0).Select(v => v.Key)), "ids in the file");
            HashSet<string> used = new HashSet<string>();
            foreach (JsonElement request in Requests(root))
            {
                string name = request.GetProperty("name").GetString()!;
                CoreAssert.True(request.GetProperty("request").GetProperty("description").GetString()!.Contains("Role: ", StringComparison.Ordinal) || Path_(request) == "/mcp", name + " names its role");
                CoreAssert.True(request.GetProperty("event").EnumerateArray().Any(e => e.GetProperty("listen").GetString() == "test" && e.GetProperty("script").GetRawText().Contains("pm.test(", StringComparison.Ordinal)), name + " has a test");
                foreach (string variable in ApiStep.Variables(request.GetProperty("request").GetRawText()))
                {
                    CoreAssert.True(variables.ContainsKey(variable) || PostmanDocument.Local.Contains(variable), name + " uses the unknown variable " + variable);
                    used.Add(variable);
                }
            }
            string scripts = root.GetProperty("event").GetRawText() + String.Concat(Requests(root).Select(r => r.GetProperty("event").GetRawText()));
            CoreAssert.Equal("dashboardUrl", String.Join(", ", variables.Keys.Where(v => !used.Contains(v) && !scripts.Contains("\\u0022" + v + "\\u0022", StringComparison.Ordinal) && !scripts.Contains("\\\"" + v + "\\\"", StringComparison.Ordinal))), "variables that nothing uses");
            return Task.CompletedTask;
        }

        private static Task FieldsAsync()
        {
            Dictionary<string, ApiExample> examples = RestDocument.Extract(Load(_RestFile));
            int compared = 0;
            foreach (ApiRoute route in RouteTable.All.Where(r => r.ResponseType != null && !RestDocument.IsBodyForm(r)))
            {
                JsonElement response = JsonDocument.Parse(examples[ApiStep.Key(route)].Response).RootElement;
                Compare(route.ResponseType!, response, ApiStep.Key(route));
                if (route.ResponseType!.IsGenericType)
                {
                    JsonElement objects = response.GetProperty("objects");
                    CoreAssert.True(objects.GetArrayLength() > 0, "the example of " + ApiStep.Key(route) + " shows a record");
                    Compare(route.ResponseType!.GetGenericArguments()[0], objects[0], ApiStep.Key(route));
                }
                compared++;
            }
            CoreAssert.True(compared > 90, "examples compared: " + compared);
            return Task.CompletedTask;
        }

        private static void Compare(Type type, JsonElement value, string where)
        {
            List<string> expected = type.GetProperties().Where(p => p.GetCustomAttribute<JsonIgnoreAttribute>()?.Condition != JsonIgnoreCondition.Always).Select(p => JsonNamingPolicy.CamelCase.ConvertName(p.Name)).OrderBy(n => n, StringComparer.Ordinal).ToList();
            CoreAssert.Equal(String.Join(",", expected), String.Join(",", value.EnumerateObject().Select(p => p.Name).OrderBy(n => n, StringComparer.Ordinal)), "fields of " + type.Name + " in the example of " + where);
        }

        private static Task DetectsAsync()
        {
            string file = Load(_RestFile);
            RestDocument rest = new RestDocument(new ContractFile());
            Dictionary<string, ApiExample> examples = RestDocument.Extract(file);
            CoreAssert.Equal(RouteTable.All.Count, examples.Count, "examples in the file");
            examples.Remove("GET /api/v1/runs/{id}");
            CoreAssert.Throws<InvalidOperationException>(() => rest.Render(examples), "a route without an example");
            string role = file.Replace("Role: `systemAdministrator`.", "Role: `viewer`.", StringComparison.Ordinal);
            CoreAssert.Throws<InvalidOperationException>(() => Same(rest.Render(RestDocument.Extract(role)), role, _RestFile), "a wrong role in the file");
            Dictionary<string, ApiExample> tools = McpDocument.Extract(Load(_McpFile));
            CoreAssert.Equal(McpToolTable.All.Count, tools.Count, "tool examples in the file");
            tools.Remove("waffle_whoami");
            CoreAssert.Throws<InvalidOperationException>(() => McpDocument.Render(tools), "a tool without an example");
            CoreAssert.True(ApiStep.RouteOf("GET", "/api/v1/nothing") == null && ApiStep.RouteOf("GET", "/api/v1/runs/{{runId}}?a=b")!.Path == "/api/v1/runs/{id}" && ApiStep.RouteOf("GET", "/api/v1/request-history/summary")!.Path.EndsWith("/summary", StringComparison.Ordinal), "routes are found");
            return Task.CompletedTask;
        }
    }
}
