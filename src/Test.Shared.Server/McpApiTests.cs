namespace Test.Shared.Server
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Net;
    using System.Net.Http;
    using System.Net.Sockets;
    using System.Text;
    using System.Text.Json;
    using System.Text.Json.Nodes;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Test.Shared.Server.Support;
    using Touchstone.Core;
    using Voltaic.Core;
    using Voltaic.Mcp;
    using Waffle.Reporting;
    using Waffle.Server;
    using Waffle.Server.Core;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Errors;
    using Waffle.Server.Core.Models;
    using Waffle.Server.Core.Content;
    using Waffle.Server.Mcp;

    /// <summary>
    /// The MCP endpoint: transport, sign-in, sessions, and the work a client does with it.
    /// </summary>
    public static class McpApiTests
    {
        private const string _Initialize = "{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"initialize\",\"params\":{\"protocolVersion\":\"2025-06-18\",\"capabilities\":{},\"clientInfo\":{\"name\":\"test\",\"version\":\"1\"}}}";
        private static readonly HttpClient _Http = new HttpClient();

        /// <summary>
        /// Build the suite.
        /// </summary>
        /// <param name="kind">Database.</param>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite(TestDatabaseEnum kind)
        {
            ScriptedExecutor executor = new ScriptedExecutor();
            ApiSuite suite = new ApiSuite("ServerMcpApi", "MCP endpoint", kind) { Options = () => new ServerOptions { Executors = new List<Func<ServerServices, Waffle.Server.Core.Runs.IRunExecutor>> { services => executor } } };
            suite.Settings["WAFFLE_REQUEST_HISTORY_ENABLED"] = "true";
            suite.Settings["WAFFLE_REST_MAX_BODY_BYTES"] = "200000";
            suite.Add("Connect", "A client gets the name, version, instructions, capabilities and resources", ConnectAsync);
            suite.Add("Stateless", "A client of the revision without sessions can list and call", StatelessAsync);
            suite.Add("SignIn", "Every form of REST credentials works, and wrong, revoked and ended ones stop at once", SignInAsync);
            suite.Add("Sessions", "A session belongs to its caller, can be ended, and unknown ones are refused", SessionsAsync);
            suite.Add("Transport", "Streams, origins, sizes and broken messages get the right status", TransportAsync);
            suite.Add("Inner", "The inner listener answers nobody but the server", InnerAsync);
            suite.Add("Concurrent", "Calls of several callers at the same time keep their identity", ConcurrentAsync);
            suite.Add("RateLimit", "A client that calls too fast is told so and can go on", RateLimitAsync);
            suite.Add("Evaluate", "A client plans, starts, follows and explains a run", (h, ct) => EvaluateAsync(h, ct));
            suite.Add("Request", "The request of a run is the one of the REST interface, starts the same run again, and has the same errors", RequestAsync);
            suite.Add("Limit", "A run without a limit that can stop it is not started", LimitAsync);
            suite.Add("Control", "A run can be paused, continued and cancelled", ControlAsync);
            suite.Add("Results", "Results, comparisons and explanations match the REST interface", ResultsAsync);
            suite.Add("Content", "Captured content comes in ranges that fit together, as text or base64", ContentAsync);
            suite.Add("Records", "Calls are in the request history and the audit log, without results", RecordsAsync);
            suite.Add("Cancelled", "A client that goes away ends the work of its call", CancelledAsync);
            suite.Add("Stop", "The server stops with sessions open, and answers again after a restart", StopAsync);
            return suite.Build();
        }

        private static async Task<string> SubjectAsync(ApiClient client, bool prices, CancellationToken ct, string endpoint = "http://127.0.0.1:9/v1")
        {
            Dictionary<string, object> body = new Dictionary<string, object> { { "name", "mcp " + Guid.NewGuid().ToString("N") }, { "access", "api" }, { "provider", "openai" }, { "endpoint", endpoint }, { "model", "m" } };
            if (prices)
            {
                body["inputPricePerMillionTokens"] = 1;
                body["outputPricePerMillionTokens"] = 2;
            }
            return await SampleWorld.IdAsync(client, "subjects", body, ct).ConfigureAwait(false);
        }

        private static async Task<JsonElement> WaitAsync(McpTestClient client, string run, string state, CancellationToken ct)
        {
            for (int i = 0; i < 2400; i++)
            {
                JsonElement ret = (await client.CallAsync("waffle_get_run", new { runId = run }, ct).ConfigureAwait(false)).Good().Json;
                if (ret.GetProperty("state").GetString() == state) return ret;
                await Task.Delay(25, ct).ConfigureAwait(false);
            }
            throw new InvalidOperationException("The run never became " + state + ".");
        }

        private static async Task<ApiReply> PostAsync(string url, string body, Dictionary<string, string>? headers, CancellationToken ct, string method = "POST")
        {
            using HttpRequestMessage request = new HttpRequestMessage(new HttpMethod(method), url);
            if (method == "POST") request.Content = new StringContent(body, Encoding.UTF8, "application/json");
            request.Headers.TryAddWithoutValidation("accept", "application/json, text/event-stream");
            foreach (KeyValuePair<string, string> header in headers ?? new Dictionary<string, string>()) request.Headers.TryAddWithoutValidation(header.Key, header.Value);
            using HttpResponseMessage response = await _Http.SendAsync(request, ct).ConfigureAwait(false);
            return new ApiReply(method + " " + url, response, await response.Content.ReadAsByteArrayAsync(ct).ConfigureAwait(false));
        }

        private static async Task ConnectAsync(ServerHost host, CancellationToken ct)
        {
            ApiReply reply = await PostAsync(host.Server.BaseUrl + "/mcp", _Initialize, host.Viewer.Headers, ct).ConfigureAwait(false);
            JsonElement result = reply.Expect(200).Json.GetProperty("result");
            CoreAssert.True(reply.Headers["mcp-session-id"].Length > 20 && reply.Headers["content-type"].StartsWith("application/json", StringComparison.Ordinal) && reply.Headers.ContainsKey("x-request-id"), "headers");
            CoreAssert.Equal("Waffle " + host.Server.Version, result.GetProperty("serverInfo").GetProperty("name").GetString() + " " + result.GetProperty("serverInfo").GetProperty("version").GetString(), "server");
            CoreAssert.Equal(McpEndpoint.Instructions, result.GetProperty("instructions").GetString(), "instructions");
            foreach (string word in McpEndpoint.Instructions.Split(' ', ',', '.', ';').Where(w => w.StartsWith("waffle_", StringComparison.Ordinal))) CoreAssert.True(McpToolTable.Find(word) != null, "the instructions name " + word);
            CoreAssert.True(result.GetProperty("capabilities").TryGetProperty("tools", out _) && result.GetProperty("capabilities").TryGetProperty("resources", out _), "capabilities");
            using McpTestClient client = await McpTestClient.ConnectAsync(host.Viewer, ct).ConfigureAwait(false);
            await client.Inner.PingAsync(10000, ct).ConfigureAwait(false);
            JsonElement resources = (await client.RequestAsync("resources/list", new { }, ct).ConfigureAwait(false)).GetProperty("resources");
            CoreAssert.Equal(4, resources.GetArrayLength(), "resources");
            Dictionary<string, string> schemas = new Dictionary<string, string> { { "waffle://schemas/report", EvaluationReport.CurrentSchemaVersion }, { "waffle://schemas/report/1.0", "1.0" } };
            foreach (JsonElement resource in resources.EnumerateArray())
            {
                string uri = resource.GetProperty("uri").GetString()!;
                JsonElement content = (await client.RequestAsync("resources/read", new { uri }, ct).ConfigureAwait(false)).GetProperty("contents")[0];
                JsonElement document = JsonDocument.Parse(content.GetProperty("text").GetString()!).RootElement;
                if (schemas.TryGetValue(uri, out string? version)) CoreAssert.True(document.GetProperty("$id").GetString()!.EndsWith("waffle-report-" + version + ".schema.json", StringComparison.Ordinal), uri + ": " + document.GetProperty("$id").GetString());
                else CoreAssert.True(document.GetArrayLength() > 15, uri);
            }
            CoreAssert.Equal(new EvaluationReport().SchemaVersion, schemas["waffle://schemas/report"], "the schema at the plain address is the one that new reports carry");
            JsonRpcResponse missing = await client.Inner.CallAsync("resources/read", new { uri = "waffle://nothing" }, 10000, ct).ConfigureAwait(false);
            CoreAssert.True(missing.Error != null, "an unknown resource is an error");
            JsonRpcResponse unknown = await client.Inner.CallAsync("tools/call", new { name = "waffle_delete_everything", arguments = new { } }, 10000, ct).ConfigureAwait(false);
            CoreAssert.Equal(-32602, unknown.Error!.Code, "an unknown tool");
            JsonElement me = (await client.CallAsync("waffle_whoami", null, ct).ConfigureAwait(false)).Good().Json;
            CoreAssert.True(me.GetProperty("user").GetProperty("id").GetString() == host.Viewer.UserId && me.GetProperty("role").GetString() == "viewer" && me.GetProperty("unavailableTools").GetArrayLength() == McpToolTable.All.Count(t => t.Role != RoleEnum.Viewer), "whoami: " + me.GetRawText());
        }

        private static async Task StatelessAsync(ServerHost host, CancellationToken ct)
        {
            using McpHttpClient client = new McpHttpClient();
            foreach (KeyValuePair<string, string> header in host.Admin.Headers) client.SetRequestHeader(header.Key, header.Value);
            CoreAssert.True(await client.ConnectStatelessAsync(host.Server.BaseUrl, "/mcp", null, false, ct).ConfigureAwait(false), "connect");
            CoreAssert.True(client.IsStateless && (await client.DiscoverAsync(ct).ConfigureAwait(false)).Instructions == McpEndpoint.Instructions, "discover");
            McpListToolsResult tools = await client.CallStatelessAsync<McpListToolsResult>("tools/list", null, null, ct).ConfigureAwait(false);
            CoreAssert.Equal(McpToolTable.All.Count(t => t.Role != Waffle.Server.Core.Enums.RoleEnum.SystemAdministrator), tools.Tools.Count, "tools");
            JsonRpcResponse reply = await client.CallToolStatelessAsync("waffle_whoami", new { }, null, 1, ct).ConfigureAwait(false);
            CoreAssert.True(new McpToolReply("waffle_whoami", ServerJson.ToElement(reply.Result)).Good().Text.Contains(host.Admin.UserId, StringComparison.Ordinal), "call");
            JsonRpcResponse listen = await client.ListenAsync(new McpSubscriptionFilter(), ct).ConfigureAwait(false);
            CoreAssert.Equal(-32601, listen.Error!.Code, "there is nothing to listen to");
        }

        private static async Task SignInAsync(ServerHost host, CancellationToken ct)
        {
            JsonElement created = (await host.Admin.PostAsync("/api/v1/credentials", new { name = "mcp", role = "viewer" }, ct).ConfigureAwait(false)).Expect(201).Json;
            string access = created.GetProperty("credential").GetProperty("accessKey").GetString()!;
            string secret = created.GetProperty("secretKey").GetString()!;
            List<Dictionary<string, string>> forms = new List<Dictionary<string, string>>
            {
                new Dictionary<string, string> { { "authorization", "Bearer " + access + ":" + secret } },
                new Dictionary<string, string> { { "x-access-key", access }, { "x-secret-key", secret } },
                new Dictionary<string, string> { { "x-token", host.Admin.Token! } }
            };
            List<McpTestClient> clients = new List<McpTestClient>();
            foreach (Dictionary<string, string> form in forms)
            {
                ApiClient caller = new ApiClient(host.Server.BaseUrl);
                foreach (KeyValuePair<string, string> header in form) caller.Headers[header.Key] = header.Value;
                McpTestClient client = await McpTestClient.ConnectAsync(caller, ct).ConfigureAwait(false);
                clients.Add(client);
                JsonElement me = (await client.CallAsync("waffle_whoami", null, ct).ConfigureAwait(false)).Good().Json;
                CoreAssert.Equal(form.ContainsKey("x-token") ? "tenantAdministrator" : "viewer", me.GetProperty("role").GetString(), String.Join(",", form.Keys) + " role");
            }
            (await clients[0].CallAsync("waffle_plan_run", new { subjectId = "x" }, ct).ConfigureAwait(false)).Fails(ErrorCodes.AccessDenied);
            foreach (Dictionary<string, string>? wrong in new Dictionary<string, string>?[] { null, new Dictionary<string, string> { { "authorization", "Bearer nonsense" } }, new Dictionary<string, string> { { "authorization", "Bearer " + access + ":wrong" } } })
            {
                ApiReply reply = await PostAsync(host.Server.BaseUrl + "/mcp", _Initialize, wrong, ct).ConfigureAwait(false);
                reply.Fails(401, "notAuthenticated");
                CoreAssert.Equal("Bearer", reply.Headers["www-authenticate"], "challenge");
            }
            (await host.Admin.PutAsync("/api/v1/credentials/" + created.GetProperty("credential").GetProperty("id").GetString(), new { active = false }, ct).ConfigureAwait(false)).Expect(200);
            foreach (McpTestClient client in clients.Take(2)) await RefusedAsync(() => client.CallAsync("waffle_whoami", null, ct), "a revoked credential").ConfigureAwait(false);
            (await clients[2].CallAsync("waffle_whoami", null, ct).ConfigureAwait(false)).Good();
            foreach (McpTestClient client in clients) client.Dispose();

            JsonElement old = (await host.Admin.PostAsync("/api/v1/credentials", new { name = "short", expiresUtc = DateTime.UtcNow.AddSeconds(2) }, ct).ConfigureAwait(false)).Expect(201).Json;
            using McpTestClient expiring = await McpTestClient.ConnectAsync(new ApiClient(host.Server.BaseUrl, old.GetProperty("credential").GetProperty("accessKey").GetString() + ":" + old.GetProperty("secretKey").GetString()), ct).ConfigureAwait(false);
            (await expiring.CallAsync("waffle_whoami", null, ct).ConfigureAwait(false)).Good();
            await Task.Delay(2200, ct).ConfigureAwait(false);
            await RefusedAsync(() => expiring.CallAsync("waffle_whoami", null, ct), "an expired credential").ConfigureAwait(false);

            ApiClient person = await ApiClient.LoginAsync(host.Server.BaseUrl, "viewer@a", ServerHost.Password, ct).ConfigureAwait(false);
            using McpTestClient leaving = await McpTestClient.ConnectAsync(person, ct).ConfigureAwait(false);
            (await person.PostAsync("/api/v1/auth/logout", null, ct).ConfigureAwait(false)).Expect(204);
            await RefusedAsync(() => leaving.CallAsync("waffle_whoami", null, ct), "an ended session").ConfigureAwait(false);
        }

        private static async Task RefusedAsync(Func<Task> work, string what)
        {
            try
            {
                await work().ConfigureAwait(false);
            }
            catch (Exception e) when (e is HttpRequestException || e is InvalidOperationException)
            {
                CoreAssert.True(e.ToString().Contains("401", StringComparison.Ordinal), what + " should get 401 but got " + e.Message);
                return;
            }
            throw new InvalidOperationException(what + " still works.");
        }

        private static async Task SessionsAsync(ServerHost host, CancellationToken ct)
        {
            string url = host.Server.BaseUrl + "/mcp";
            string session = (await PostAsync(url, _Initialize, host.Admin.Headers, ct).ConfigureAwait(false)).Expect(200).Headers["mcp-session-id"];
            Dictionary<string, string> mine = new Dictionary<string, string>(host.Admin.Headers) { { "mcp-session-id", session }, { "mcp-protocol-version", "2025-06-18" } };
            CoreAssert.Equal(0L, (await PostAsync(url, "{\"jsonrpc\":\"2.0\",\"method\":\"notifications/initialized\"}", mine, ct).ConfigureAwait(false)).Expect(202).Bytes.LongLength, "a notification has no answer");
            string call = "{\"jsonrpc\":\"2.0\",\"id\":2,\"method\":\"tools/call\",\"params\":{\"name\":\"waffle_whoami\"}}";
            (await PostAsync(url, call, mine, ct).ConfigureAwait(false)).Expect(200);
            foreach (ApiClient other in new ApiClient[] { host.Viewer, host.OtherAdmin, host.System })
            {
                Dictionary<string, string> theirs = new Dictionary<string, string>(other.Headers) { { "mcp-session-id", session } };
                ApiReply stolen = await PostAsync(url, call, theirs, ct).ConfigureAwait(false);
                CoreAssert.True((stolen.Status == 403 || stolen.Status == 404) && !stolen.Text.Contains("tenant", StringComparison.OrdinalIgnoreCase), "a session of another caller: " + stolen.Status + " " + stolen.Text);
                ApiReply ended = await PostAsync(url, "", theirs, ct, "DELETE").ConfigureAwait(false);
                CoreAssert.True(ended.Status >= 400, "ending the session of another caller: " + ended.Status);
            }
            (await PostAsync(url, call, mine, ct).ConfigureAwait(false)).Expect(200);
            CoreAssert.True((await PostAsync(url, "", mine, ct, "DELETE").ConfigureAwait(false)).Status < 300, "end");
            (await PostAsync(url, call, mine, ct).ConfigureAwait(false)).Expect(404);
            (await PostAsync(url, call, host.Admin.Headers, ct).ConfigureAwait(false)).Expect(400);
        }

        private static async Task TransportAsync(ServerHost host, CancellationToken ct)
        {
            string url = host.Server.BaseUrl + "/mcp";
            ApiReply stream = await PostAsync(url, "", host.Admin.Headers, ct, "GET").ConfigureAwait(false);
            CoreAssert.Equal("POST, DELETE", stream.Expect(405).Headers["allow"], "no stream");
            (await PostAsync(url, "", null, ct, "DELETE").ConfigureAwait(false)).Fails(401, "notAuthenticated");
            CoreAssert.True((await PostAsync(url, "{", host.Admin.Headers, ct).ConfigureAwait(false)).Status == 400, "broken JSON");
            (await PostAsync(url, "{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"" + new string('x', 200001) + "\"}", host.Admin.Headers, ct).ConfigureAwait(false)).Fails(413, "tooLarge");
            foreach (KeyValuePair<string, int> origin in new Dictionary<string, int> { { "http://evil.example", 403 }, { "http://127.0.0.1:8841", 200 }, { host.Server.BaseUrl, 200 } })
            {
                ApiReply reply = await PostAsync(url, _Initialize, new Dictionary<string, string>(host.Admin.Headers) { { "origin", origin.Key } }, ct).ConfigureAwait(false);
                CoreAssert.Equal(origin.Value, reply.Status, "origin " + origin.Key);
                if (origin.Key.EndsWith("8841", StringComparison.Ordinal)) CoreAssert.True(reply.Headers["access-control-allow-origin"] == origin.Key && reply.Headers["access-control-expose-headers"].Contains("mcp-session-id", StringComparison.Ordinal), "CORS");
            }
            ApiReply preflight = await PostAsync(url, "", new Dictionary<string, string> { { "origin", "http://127.0.0.1:8841" }, { "access-control-request-method", "POST" } }, ct, "OPTIONS").ConfigureAwait(false);
            CoreAssert.True(preflight.Expect(204).Headers["access-control-allow-headers"].Contains("mcp-protocol-version", StringComparison.Ordinal), "preflight");
            // Headers that a client invents must not reach the inner listener.
            ApiReply forged = await PostAsync(url, _Initialize, new Dictionary<string, string> { { "x-waffle-mcp-secret", "x" }, { "x-waffle-mcp-handle", "y" } }, ct).ConfigureAwait(false);
            forged.Fails(401, "notAuthenticated");
        }

        private static async Task InnerAsync(ServerHost host, CancellationToken ct)
        {
            string address = host.Server.McpAddress;
            CoreAssert.True(address.StartsWith("http://127.0.0.1:", StringComparison.Ordinal) && !address.StartsWith(host.Server.BaseUrl, StringComparison.Ordinal), "address " + address);
            foreach (Dictionary<string, string> headers in new Dictionary<string, string>[] { host.System.Headers, new Dictionary<string, string> { { "x-waffle-mcp-secret", new string('0', 64) }, { "x-waffle-mcp-handle", "x" } } })
            {
                CoreAssert.Equal(401, (await PostAsync(address, _Initialize, headers, ct).ConfigureAwait(false)).Status, "direct request");
            }
            foreach (string path in new string[] { "/rpc", "/events" })
            {
                CoreAssert.True((await PostAsync(address.Replace("/mcp", path, StringComparison.Ordinal), _Initialize, host.System.Headers, ct).ConfigureAwait(false)).Status >= 400, "inner " + path);
            }
        }

        private static async Task ConcurrentAsync(ServerHost host, CancellationToken ct)
        {
            List<ApiClient> callers = new List<ApiClient> { host.System, host.Admin, host.Viewer, host.OtherAdmin, host.OtherViewer };
            List<McpTestClient> clients = new List<McpTestClient>();
            foreach (ApiClient caller in callers) clients.Add(await McpTestClient.ConnectAsync(caller, ct).ConfigureAwait(false));
            await Task.WhenAll(Enumerable.Range(0, 150).Select(async i =>
            {
                int who = i % callers.Count;
                JsonElement me = (await clients[who].CallAsync("waffle_whoami", null, ct).ConfigureAwait(false)).Good().Json;
                CoreAssert.Equal(callers[who].UserId, me.GetProperty("user").GetProperty("id").GetString(), "caller of call " + i);
            })).ConfigureAwait(false);
            foreach (McpTestClient client in clients) client.Dispose();
        }

        private static async Task RateLimitAsync(ServerHost host, CancellationToken ct)
        {
            using McpTestClient client = await McpTestClient.ConnectAsync(host.OtherViewer, ct).ConfigureAwait(false);
            List<JsonElement> replies = (await Task.WhenAll(Enumerable.Range(0, 400).Select(_ => client.RequestAsync("tools/call", new { name = "waffle_whoami", arguments = new { } }, ct))).ConfigureAwait(false)).ToList();
            int limited = replies.Count(McpTestClient.IsLimited);
            CoreAssert.True(limited > 0 && limited < 400 && replies.Where(McpTestClient.IsLimited).All(r => r.GetProperty("isError").GetBoolean()), "calls refused: " + limited);
            (await client.CallAsync("waffle_whoami", null, ct).ConfigureAwait(false)).Good();
        }

        private static async Task RequestAsync(ServerHost host, CancellationToken ct)
        {
            using McpTestClient admin = await McpTestClient.ConnectAsync(host.Admin, ct).ConfigureAwait(false);
            using McpTestClient viewer = await McpTestClient.ConnectAsync(host.Viewer, ct).ConfigureAwait(false);
            using McpTestClient other = await McpTestClient.ConnectAsync(host.OtherAdmin, ct).ConfigureAwait(false);
            string subject = await SubjectAsync(host.Admin, false, ct).ConfigureAwait(false);
            string profile = await SampleWorld.IdAsync(host.Admin, "profiles", new { name = "mcp " + Guid.NewGuid().ToString("N"), document = new { schemaVersion = "1.0", name = "mine", defaults = new { trials = 2 } } }, ct).ConfigureAwait(false);
            string run = (await admin.CallAsync("waffle_start_run", new { subjectId = subject, profileId = profile, selection = new string[] { "ambiguity" }, settings = new { seed = 5 }, maxTokens = 90000, name = "to repeat", labels = new { team = "a" }, idempotencyKey = "request-1" }, ct).ConfigureAwait(false)).Good().Json.GetProperty("runId").GetString()!;
            await WaitAsync(admin, run, "completed", ct).ConfigureAwait(false);

            async Task<JsonObject> Read()
            {
                JsonObject ret = (JsonObject)JsonNode.Parse((await viewer.CallAsync("waffle_get_run_request", new { runId = run }, ct).ConfigureAwait(false)).Good().Json.GetRawText())!;
                string next = ret["nextStep"]!.GetValue<string>();
                ret.Remove("nextStep");
                CoreAssert.True(ret.All(f => f.Value != null), "a field without a value is left out: " + ret.ToJsonString());
                JsonObject rest = (JsonObject)JsonNode.Parse((await host.Viewer.GetAsync("/api/v1/runs/" + run + "/request", ct).ConfigureAwait(false)).Expect(200).Text)!;
                foreach (string empty in rest.Where(f => f.Value == null).Select(f => f.Key).ToList()) rest.Remove(empty);
                CoreAssert.True(JsonNode.DeepEquals(rest, ret), "the same request as in REST: " + ret.ToJsonString());
                CoreAssert.Equal(ret["profile"] == null, next.StartsWith("waffle_plan_run", StringComparison.Ordinal), "next step: " + next);
                return ret;
            }
            JsonObject request = await Read().ConfigureAwait(false);
            CoreAssert.True(request["name"]!.GetValue<string>() == "to repeat" && request["profileId"]!.GetValue<string>() == profile && request["idempotencyKey"] == null && request["settings"]!["limits"]!["maxTokens"]!.GetValue<long>() == 90000, "what was asked for: " + request.ToJsonString());
            string second = (await admin.CallAsync("waffle_start_run", request, ct).ConfigureAwait(false)).Good().Json.GetProperty("runId").GetString()!;
            JsonElement first = (await admin.CallAsync("waffle_get_run", new { runId = run }, ct).ConfigureAwait(false)).Good().Json;
            JsonElement again = await WaitAsync(admin, second, "completed", ct).ConfigureAwait(false);
            foreach (string field in new string[] { "seed", "trials", "caseCount", "maxTokens", "selection", "labels" }) CoreAssert.Equal(first.GetProperty(field).GetRawText(), again.GetProperty(field).GetRawText(), field + " of the repeated run");
            CoreAssert.True(second != run, "a new run");

            (await host.Admin.SendAsync("PUT", "/api/v1/profiles/" + profile, new { document = new { schemaVersion = "1.0", name = "mine", defaults = new { trials = 5 } } }, ct).ConfigureAwait(false)).Expect(200);
            request = await Read().ConfigureAwait(false);
            CoreAssert.True(request["profileId"] == null && request["profile"]!["defaults"]!["trials"]!.GetValue<int>() == 2, "a changed profile comes as it was: " + request.ToJsonString());

            (await other.CallAsync("waffle_get_run_request", new { runId = run }, ct).ConfigureAwait(false)).Fails(ErrorCodes.NotFound);
            (await admin.CallAsync("waffle_get_run_request", new { runId = "run_gone" }, ct).ConfigureAwait(false)).Fails(ErrorCodes.NotFound);
            string imported = (await SampleWorld.ImportAsync(host.Admin, await TestReports.OtherAsync().ConfigureAwait(false), "no request", ct).ConfigureAwait(false)).RunId!;
            (await viewer.CallAsync("waffle_get_run_request", new { runId = imported }, ct).ConfigureAwait(false)).Fails(ErrorCodes.InvalidState);
        }

        private static async Task EvaluateAsync(ServerHost host, CancellationToken ct)
        {
            using McpTestClient admin = await McpTestClient.ConnectAsync(host.Admin, ct).ConfigureAwait(false);
            string subject = await SubjectAsync(host.Admin, true, ct).ConfigureAwait(false);
            JsonElement found = (await admin.CallAsync("waffle_enumerate_subjects", new { active = true }, ct).ConfigureAwait(false)).Good().Json;
            CoreAssert.True(found.GetProperty("objects").EnumerateArray().Any(o => o.GetProperty("id").GetString() == subject), "subject in the list");
            object open = new { subjectId = subject, selection = new string[] { "ambiguity" }, settings = new { trials = 2, variants = 1 } };
            JsonElement plan = (await admin.CallAsync("waffle_plan_run", open, ct).ConfigureAwait(false)).Good().Json;
            CoreAssert.True(plan.GetProperty("trials").GetInt64() > 0 && plan.GetProperty("estimatedCostUsd").GetDecimal() > 0 && plan.GetProperty("nextStep").GetString()!.Contains("maxTokens", StringComparison.Ordinal) && plan.GetProperty("limits").GetArrayLength() == 0, "plan: " + plan.GetRawText());
            CoreAssert.True(plan.GetProperty("settings").EnumerateArray().Any(s => s.GetProperty("name").GetString() == "trials" && s.GetProperty("value").GetString() == "2") && plan.GetProperty("settings").GetArrayLength() < 30, "only settings that were chosen: " + plan.GetProperty("settings").GetArrayLength());
            object request = new { subjectId = subject, selection = new string[] { "ambiguity" }, settings = new { trials = 2, variants = 1 }, maxTokens = 90000, name = "from mcp", idempotencyKey = "mcp-1", labels = new { via = "mcp" } };
            JsonElement started = (await admin.CallAsync("waffle_start_run", request, ct).ConfigureAwait(false)).Good().Json;
            string run = started.GetProperty("runId").GetString()!;
            CoreAssert.True(!started.GetProperty("repeated").GetBoolean() && started.GetProperty("estimate").GetProperty("estimatedRequests").GetInt64() > 0, "started: " + started.GetRawText());
            JsonElement again = (await admin.CallAsync("waffle_start_run", request, ct).ConfigureAwait(false)).Good().Json;
            CoreAssert.True(again.GetProperty("repeated").GetBoolean() && again.GetProperty("runId").GetString() == run, "the same key gives the same run");
            McpToolReply other = (await admin.CallAsync("waffle_start_run", new { subjectId = subject, selection = new string[] { "agency" }, maxTokens = 90000, idempotencyKey = "mcp-1" }, ct).ConfigureAwait(false)).Fails(ErrorCodes.IdempotencyMismatch);
            CoreAssert.Equal(run, other.Json.GetProperty("parameters").GetProperty("runId").GetString(), "the run that has the key");
            JsonElement done = await WaitAsync(admin, run, "completed", ct).ConfigureAwait(false);
            CoreAssert.True(done.GetProperty("maxTokens").GetInt64() == 90000 && done.GetProperty("trials").GetInt32() == 2 && done.GetProperty("labels").GetProperty("via").GetString() == "mcp", "limits, settings and labels reach the run");
            foreach (string field in new string[] { "totalTokens", "totalTokensWithoutJudge", "totalRequests", "totalRequestsWithoutJudge" }) CoreAssert.True(done.GetProperty(field).GetInt64() > 0, field);
            CoreAssert.True(done.GetProperty("totalCostWithoutJudgeUsd").GetRawText() == done.GetProperty("totalCostUsd").GetRawText() && plan.GetProperty("estimatedJudgeRequests").GetInt64() == 0, "without a judge both are the same");
            JsonElement summary = (await admin.CallAsync("waffle_get_run_summary", new { runId = run }, ct).ConfigureAwait(false)).Good().Json;
            string dimension = summary.GetProperty("dimensions")[0].GetProperty("dimension").GetString()!;
            JsonElement why = (await admin.CallAsync("waffle_explain_score", new { runId = run, dimension }, ct).ConfigureAwait(false)).Good().Json;
            CoreAssert.True(why.GetProperty("subDimensions").GetArrayLength() > 0 && why.GetProperty("how").GetString()!.Length > 50, "explanation");
        }

        private static async Task LimitAsync(ServerHost host, CancellationToken ct)
        {
            using McpTestClient admin = await McpTestClient.ConnectAsync(host.Admin, ct).ConfigureAwait(false);
            string priced = await SubjectAsync(host.Admin, true, ct).ConfigureAwait(false);
            string free = await SubjectAsync(host.Admin, false, ct).ConfigureAwait(false);
            string limited = await SampleWorld.IdAsync(host.Admin, "profiles", new { name = "limited " + Guid.NewGuid().ToString("N"), document = new { schemaVersion = "1.0", name = "p", defaults = new { trials = 1, limits = new { maxTokens = 5000 } } } }, ct).ConfigureAwait(false);
            string open = await SampleWorld.IdAsync(host.Admin, "profiles", new { name = "open " + Guid.NewGuid().ToString("N"), document = new { schemaVersion = "1.0", name = "p", defaults = new { trials = 1 } } }, ct).ConfigureAwait(false);
            string[] selection = new string[] { "ambiguity" };
            long before = await RunsAsync(host, ct).ConfigureAwait(false);
            List<object> refused = new List<object>
            {
                new { subjectId = priced, selection }, new { subjectId = priced, selection, profileId = open },
                new { subjectId = priced, selection, settings = new { limits = new { maxRequests = 5 } } }
            };
            foreach (object request in refused)
            {
                McpToolReply reply = (await admin.CallAsync("waffle_start_run", request, ct).ConfigureAwait(false)).Fails(ErrorCodes.ValidationFailed, "maxTokens", "required");
                CoreAssert.True(Int64.Parse(reply.Json.GetProperty("parameters").GetProperty("estimatedTokens").GetString()!, System.Globalization.CultureInfo.InvariantCulture) > 0, "the refusal holds the estimate");
            }
            (await admin.CallAsync("waffle_start_run", new { subjectId = priced, selection, maxTokens = 10, settings = new { limits = new { maxTokens = 20 } } }, ct).ConfigureAwait(false)).Fails(ErrorCodes.ValidationFailed, "maxTokens");
            foreach (string tool in new string[] { "waffle_start_run", "waffle_plan_run" }) (await admin.CallAsync(tool, new { subjectId = free, selection, maxCostUsd = 5 }, ct).ConfigureAwait(false)).Fails(ErrorCodes.ValidationFailed, "maxCostUsd", "invalid");
            (await admin.CallAsync("waffle_start_run", new { subjectId = priced, selection, maxTokens = 10, settings = new { limits = 3 } }, ct).ConfigureAwait(false)).Fails(ErrorCodes.ValidationFailed, "settings");
            (await admin.CallAsync("waffle_start_run", new { subjectId = priced, selection, maxTokens = 10, settings = new { nonsense = 3 } }, ct).ConfigureAwait(false)).Fails(ErrorCodes.ProfileInvalid);
            (await admin.CallAsync("waffle_start_run", new { subjectId = priced, selection = new string[] { "nonsense" }, maxTokens = 10 }, ct).ConfigureAwait(false)).Fails(ErrorCodes.SelectionInvalid);
            (await host.System.PutAsync("/api/v1/settings", new { values = new Dictionary<string, string?> { { "runs.telemetryLevel", "standard" } } }, ct).ConfigureAwait(false)).Expect(200);
            (await admin.CallAsync("waffle_start_run", new { subjectId = priced, selection, maxTokens = 10, settings = new { telemetryLevel = "full" } }, ct).ConfigureAwait(false)).Fails(ErrorCodes.ValidationFailed, "settings", "outOfRange");
            (await host.System.PutAsync("/api/v1/settings", new { values = new Dictionary<string, string?> { { "runs.telemetryLevel", null } } }, ct).ConfigureAwait(false)).Expect(200);
            CoreAssert.Equal(before, await RunsAsync(host, ct).ConfigureAwait(false), "a refused start stores no run");
            foreach (object request in new List<object> { new { subjectId = priced, selection, maxCostUsd = 5 }, new { subjectId = free, selection, maxTokens = 5000 }, new { subjectId = free, selection, profileId = limited }, new { subjectId = priced, selection, settings = new { limits = new { maxTokens = 20 } } } })
            {
                (await admin.CallAsync("waffle_start_run", request, ct).ConfigureAwait(false)).Good();
            }
            CoreAssert.Equal(before + 4, await RunsAsync(host, ct).ConfigureAwait(false), "started runs");
            McpToolReply runner = (await admin.CallAsync("waffle_start_run", new { subjectId = priced, selection, maxTokens = 10, executor = "runner" }, ct).ConfigureAwait(false)).Fails(ErrorCodes.NoExecutor);
            CoreAssert.True(runner.Json.GetProperty("parameters").GetProperty("reason").GetString()!.Length > 0 && runner.Json.GetProperty("nextStep").GetString()!.Contains("waffle_plan_run", StringComparison.Ordinal), "no executor");
        }

        private static async Task<long> RunsAsync(ServerHost host, CancellationToken ct)
        {
            return (await host.Admin.GetAsync("/api/v1/runs?maxResults=1", ct).ConfigureAwait(false)).Expect(200).Json.GetProperty("totalRecords").GetInt64();
        }

        private static async Task ControlAsync(ServerHost host, CancellationToken ct)
        {
            using McpTestClient admin = await McpTestClient.ConnectAsync(host.Admin, ct).ConfigureAwait(false);
            string subject = await SubjectAsync(host.Admin, true, ct).ConfigureAwait(false);
            string run = (await admin.CallAsync("waffle_start_run", new { subjectId = subject, selection = new string[] { "ambiguity" }, maxTokens = 1000, name = "wait for mcp" }, ct).ConfigureAwait(false)).Good().Json.GetProperty("runId").GetString()!;
            await WaitAsync(admin, run, "running", ct).ConfigureAwait(false);
            (await admin.CallAsync("waffle_explain_score", new { runId = run }, ct).ConfigureAwait(false)).Fails(ErrorCodes.InvalidState);
            (await admin.CallAsync("waffle_resume_run", new { runId = run }, ct).ConfigureAwait(false)).Fails(ErrorCodes.InvalidState);
            CoreAssert.True((await admin.CallAsync("waffle_pause_run", new { runId = run }, ct).ConfigureAwait(false)).Good().Json.GetProperty("state").GetString()!.StartsWith("paus", StringComparison.Ordinal), "pausing");
            CoreAssert.True((await WaitAsync(admin, run, "paused", ct).ConfigureAwait(false)).GetProperty("nextStep").GetString()!.Contains("waffle_resume_run", StringComparison.Ordinal), "what to do with a paused run");
            CoreAssert.Equal(0, (await admin.CallAsync("waffle_resume_run", new { runId = run }, ct).ConfigureAwait(false)).Good().Json.GetProperty("trialsToRepeat").GetInt32(), "a paused run repeats no trial");
            await WaitAsync(admin, run, "running", ct).ConfigureAwait(false);
            (await admin.CallAsync("waffle_cancel_run", new { runId = run }, ct).ConfigureAwait(false)).Good();
            await WaitAsync(admin, run, "cancelled", ct).ConfigureAwait(false);
        }

        private static async Task ResultsAsync(ServerHost host, CancellationToken ct)
        {
            using McpTestClient admin = await McpTestClient.ConnectAsync(host.Admin, ct).ConfigureAwait(false);
            string good = (await SampleWorld.ImportAsync(host.Admin, await TestReports.GoodAsync().ConfigureAwait(false), "good", ct).ConfigureAwait(false)).RunId!;
            string worse = (await SampleWorld.ImportAsync(host.Admin, await TestReports.WorseAsync().ConfigureAwait(false), "worse", ct).ConfigureAwait(false)).RunId!;
            JsonElement rest = (await host.Admin.GetAsync("/api/v1/runs/" + good, ct).ConfigureAwait(false)).Expect(200).Json;
            JsonElement mcp = (await admin.CallAsync("waffle_get_run", new { runId = good }, ct).ConfigureAwait(false)).Good().Json;
            foreach (JsonProperty field in rest.EnumerateObject()) CoreAssert.Equal(field.Value.GetRawText(), mcp.GetProperty(field.Name).GetRawText(), "run field " + field.Name);
            JsonElement compared = (await admin.CallAsync("waffle_compare_runs", new { baselineRunId = good, candidateRunId = worse, tolerance = 0 }, ct).ConfigureAwait(false)).Good().Json;
            string id = compared.GetProperty("id").GetString()!;
            JsonElement report = (await host.Admin.GetAsync("/api/v1/comparisons/" + id, ct).ConfigureAwait(false)).Expect(200).Json.GetProperty("report");
            CoreAssert.Equal(report.GetProperty("dimensions").GetArrayLength(), compared.GetProperty("dimensions").GetArrayLength(), "dimensions of the comparison");
            foreach (string part in new string[] { "dimensions", "subDimensions", "unmatchedCases" })
            {
                JsonElement got = (await admin.CallAsync("waffle_get_comparison", new { comparisonId = id, part }, ct).ConfigureAwait(false)).Good().Json;
                CoreAssert.True(got.GetProperty("part").GetString() == part && got.GetProperty("page").GetProperty("totalRecords").GetInt32() == report.GetProperty(part).GetArrayLength(), part);
            }
            JsonElement rows = (await admin.CallAsync("waffle_get_comparison", new { comparisonId = id }, ct).ConfigureAwait(false)).Good().Json.GetProperty("page").GetProperty("objects");
            CoreAssert.True(rows.EnumerateArray().Any(r => r.TryGetProperty("delta", out JsonElement delta) && delta.GetDouble() < 0), "the worse run lost points");
            (await admin.CallAsync("waffle_compare_runs", new { baselineRunId = good, candidateRunId = good }, ct).ConfigureAwait(false)).Fails(ErrorCodes.ComparisonInvalid);
            (await admin.CallAsync("waffle_compare_runs", new { candidateRunId = good }, ct).ConfigureAwait(false)).Fails(ErrorCodes.ValidationFailed, "baselineRunId");

            JsonElement overall = (await admin.CallAsync("waffle_explain_score", new { runId = worse }, ct).ConfigureAwait(false)).Good().Json;
            List<double> scores = overall.GetProperty("dimensions").EnumerateArray().Where(d => d.TryGetProperty("score", out _)).Select(d => d.GetProperty("score").GetDouble()).ToList();
            CoreAssert.True(scores.SequenceEqual(scores.OrderBy(s => s)) && Math.Abs(scores.Average() - overall.GetProperty("overallScore").GetDouble()) < 0.0001, "the overall score is the mean of the dimensions, lowest first");
            string weakest = overall.GetProperty("dimensions")[0].GetProperty("dimension").GetString()!;
            JsonElement why = (await admin.CallAsync("waffle_explain_score", new { runId = worse, dimension = weakest, maxExamples = 2 }, ct).ConfigureAwait(false)).Good().Json;
            CoreAssert.True(why.GetProperty("weakestCases").GetArrayLength() is > 0 and <= 2 && why.GetProperty("weakestCases").EnumerateArray().All(c => !c.GetProperty("passAll").GetBoolean()) && why.GetProperty("failedChecks").GetArrayLength() is > 0 and <= 2, "examples: " + why.GetRawText());
            CoreAssert.True(why.GetProperty("failedChecks").EnumerateArray().All(c => c.GetProperty("status").GetString() == "failed") && why.GetProperty("failedCheckCount").GetInt64() >= why.GetProperty("failedChecks").GetArrayLength(), "failed checks");
            CoreAssert.True((await admin.CallAsync("waffle_explain_score", new { runId = worse, dimension = "nonsense" }, ct).ConfigureAwait(false)).Fails(ErrorCodes.NotFound).Json.GetProperty("parameters").GetProperty("available").GetString()!.Contains(weakest, StringComparison.Ordinal), "the error names the dimensions of the run");
            (await admin.CallAsync("waffle_enumerate_errors", new { errorClass = "x" }, ct).ConfigureAwait(false)).Fails(ErrorCodes.ValidationFailed, "errorClass");
            (await admin.CallAsync("waffle_enumerate_errors", new { runId = good, model = "x" }, ct).ConfigureAwait(false)).Fails(ErrorCodes.ValidationFailed, "model");
        }

        private static async Task ContentAsync(ServerHost host, CancellationToken ct)
        {
            using McpTestClient admin = await McpTestClient.ConnectAsync(host.Admin, ct).ConfigureAwait(false);
            string tenant = host.Admin.TenantId;
            string text = String.Concat(Enumerable.Range(0, 400).Select(i => "caf\u00e9 \U0001F9C7 " + i + "\n"));
            Payload words = await StoreAsync(host, tenant, Encoding.UTF8.GetBytes(text), "text/plain", ct).ConfigureAwait(false);
            StringBuilder read = new StringBuilder();
            long offset = 0;
            int parts = 0;
            while (true)
            {
                JsonElement part = (await admin.CallAsync("waffle_get_payload", new { payloadId = words.Id, offset, length = 501 }, ct).ConfigureAwait(false)).Good().Json;
                CoreAssert.True(part.GetProperty("encoding").GetString() == "utf-8" && part.GetProperty("notice").GetString() == McpShape.Untrusted, "text part");
                read.Append(part.GetProperty("content").GetString());
                parts++;
                if (!part.TryGetProperty("nextOffset", out JsonElement next)) break;
                offset = next.GetInt64();
            }
            CoreAssert.True(read.ToString() == text && parts > 10, "parts fit together: " + parts);
            byte[] raw = Enumerable.Range(0, 1000).Select(i => (byte)(i * 7)).ToArray();
            Payload bytes = await StoreAsync(host, tenant, raw, "application/octet-stream", ct).ConfigureAwait(false);
            JsonElement binary = (await admin.CallAsync("waffle_get_payload", new { payloadId = bytes.Id }, ct).ConfigureAwait(false)).Good().Json;
            CoreAssert.True(binary.GetProperty("encoding").GetString() == "base64" && Convert.FromBase64String(binary.GetProperty("content").GetString()!).SequenceEqual(raw) && !binary.TryGetProperty("nextOffset", out _), "binary");
            JsonElement beyond = (await admin.CallAsync("waffle_get_payload", new { payloadId = bytes.Id, offset = 5000 }, ct).ConfigureAwait(false)).Good().Json;
            CoreAssert.True(beyond.GetProperty("length").GetInt32() == 0 && !beyond.TryGetProperty("nextOffset", out _), "beyond the end");
        }

        private static async Task<Payload> StoreAsync(ServerHost host, string tenant, byte[] content, string type, CancellationToken ct)
        {
            ContentItem item = await host.Server.Services.Content.WriteAsync(tenant, content, ct).ConfigureAwait(false);
            return await host.Server.Services.Database.Payloads.CreateAsync(new Payload { TenantId = tenant, Hash = item.Hash, SizeBytes = item.SizeBytes, StoredBytes = item.StoredBytes, ContentType = type, Sensitivity = "content" }, ct).ConfigureAwait(false);
        }

        private static async Task RecordsAsync(ServerHost host, CancellationToken ct)
        {
            using McpTestClient admin = await McpTestClient.ConnectAsync(host.Admin, ct).ConfigureAwait(false);
            Payload payload = await StoreAsync(host, host.Admin.TenantId, Encoding.UTF8.GetBytes("words that must stay out of the history"), "text/plain", ct).ConfigureAwait(false);
            (await admin.CallAsync("waffle_get_payload", new { payloadId = payload.Id }, ct).ConfigureAwait(false)).Good();
            JsonElement audit = (await host.Admin.GetAsync("/api/v1/audit-events?eventType=contentRead&maxResults=1", ct).ConfigureAwait(false)).Expect(200).Json.GetProperty("objects")[0];
            CoreAssert.True(audit.GetProperty("path").GetString() == "/mcp#waffle_get_payload" && audit.GetProperty("resourceId").GetString() == payload.Id && audit.GetProperty("method").GetString() == "POST", "audit: " + audit.GetRawText());
            await host.Server.Services.History.FlushAsync(ct).ConfigureAwait(false);
            JsonElement list = (await host.Admin.GetAsync("/api/v1/request-history?search=%2Fmcp&maxResults=100", ct).ConfigureAwait(false)).Expect(200).Json.GetProperty("objects");
            CoreAssert.True(list.GetArrayLength() > 2 && list.EnumerateArray().All(e => e.GetProperty("path").GetString() == "/mcp"), "entries");
            string id = list.EnumerateArray().First(e => e.GetProperty("requestId").GetString() == audit.GetProperty("requestId").GetString()).GetProperty("id").GetString()!;
            string entry = (await host.Admin.GetAsync("/api/v1/request-history/" + id, ct).ConfigureAwait(false)).Expect(200).Text;
            CoreAssert.True(entry.Contains("waffle_get_payload", StringComparison.Ordinal) && !entry.Contains("words that must", StringComparison.Ordinal) && !entry.Contains(host.Admin.Token!, StringComparison.Ordinal), "entry: " + entry);
            CoreAssert.True((await host.Anonymous.GetAsync("/metrics", ct).ConfigureAwait(false)).Expect(200).Text.Contains("/mcp", StringComparison.Ordinal), "metrics");
        }

        private static async Task CancelledAsync(ServerHost host, CancellationToken ct)
        {
            using TcpListener silent = new TcpListener(IPAddress.Loopback, 0);
            silent.Start();
            string subject = await SubjectAsync(host.Admin, false, ct, "http://127.0.0.1:" + ((IPEndPoint)silent.LocalEndpoint).Port + "/v1").ConfigureAwait(false);
            string url = host.Server.BaseUrl + "/mcp";
            string session = (await PostAsync(url, _Initialize, host.Admin.Headers, ct).ConfigureAwait(false)).Expect(200).Headers["mcp-session-id"];
            Dictionary<string, string> headers = new Dictionary<string, string>(host.Admin.Headers) { { "mcp-session-id", session } };
            using CancellationTokenSource leave = CancellationTokenSource.CreateLinkedTokenSource(ct);
            Task<ApiReply> call = PostAsync(url, "{\"jsonrpc\":\"2.0\",\"id\":2,\"method\":\"tools/call\",\"params\":{\"name\":\"waffle_test_subject\",\"arguments\":{\"subjectId\":\"" + subject + "\"}}}", headers, leave.Token);
            using TcpClient endpoint = await silent.AcceptTcpClientAsync(ct).AsTask().WaitAsync(TimeSpan.FromSeconds(10), ct).ConfigureAwait(false);
            await leave.CancelAsync().ConfigureAwait(false);
            try
            {
                await call.ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                // The client left.
            }
            byte[] buffer = new byte[4096];
            using CancellationTokenSource limit = CancellationTokenSource.CreateLinkedTokenSource(ct);
            limit.CancelAfter(TimeSpan.FromSeconds(10));
            try
            {
                while (await endpoint.GetStream().ReadAsync(buffer, limit.Token).ConfigureAwait(false) > 0)
                {
                    // Read the request until the server closes the connection.
                }
            }
            catch (IOException)
            {
                // Closed hard, which is just as good.
            }
        }

        private static async Task StopAsync(ServerHost host, CancellationToken ct)
        {
            using McpTestClient before = await McpTestClient.ConnectAsync(host.Admin, ct).ConfigureAwait(false);
            System.Diagnostics.Stopwatch watch = System.Diagnostics.Stopwatch.StartNew();
            await host.RestartAsync(ct).ConfigureAwait(false);
            CoreAssert.True(watch.Elapsed < TimeSpan.FromSeconds(8), "restart took " + watch.Elapsed);
            using McpTestClient after = await McpTestClient.ConnectAsync(host.Admin, ct).ConfigureAwait(false);
            (await after.CallAsync("waffle_whoami", null, ct).ConfigureAwait(false)).Good();
        }
    }
}
