namespace Test.Shared.Subjects
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics;
    using System.IO;
    using System.Linq;
    using System.Net;
    using System.Net.Http;
    using System.Net.Http.Headers;
    using System.Net.Sockets;
    using System.Text;
    using System.Text.Json.Nodes;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Packs;
    using Touchstone.Core;
    using Waffle;
    using Waffle.Cases;
    using Waffle.Execution;
    using Waffle.Graders;
    using Waffle.Subjects;
    using Waffle.Subjects.Harness;
    using Waffle.Subjects.ToolLoop;
    using Waffle.Subjects.ToolServer;
    using Waffle.Suites;

    /// <summary>
    /// Suite for the MCP server that gives harnesses the simulated tools of a case. No real harness runs here: Test.FakeHarness
    /// plays one with a small MCP client.
    /// </summary>
    public static class ToolServerTests
    {
        private const string _Suite = "Subjects-ToolServer";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Simulated tools for harnesses over MCP", new List<TestCaseDescriptor>
            {
                SuiteHelper.Case(_Suite, "Access", "Only the right token, host and origin get in, and only between Begin and End", Access),
                SuiteHelper.Case(_Suite, "Protocol", "Handshake, ping, lists, batches, notifications and errors follow the protocol", Protocol),
                SuiteHelper.Case(_Suite, "Wire", "Chunks, slow senders, broken requests and sizes above the limit", Wire),
                SuiteHelper.Case(_Suite, "Limits", "Calls of a turn and open connections are limited", LimitsHold),
                SuiteHelper.Case(_Suite, "Names", "Names with the prefixes of harnesses become those of the case", Names),
                SuiteHelper.Case(_Suite, "Adapters", "Each adapter passes the server for one run, without the token in an argument", Adapters),
                SuiteHelper.Case(_Suite, "Applicability", "Which cases run on a harness with and without the server, and why not", Applicability),
                SuiteHelper.Case(_Suite, "References", "Every reference for simulated tools passes its own checks when it is played over MCP, many at once", References),
                SuiteHelper.Case(_Suite, "FakeHarnessTurns", "A process calls tools over two turns with one state, also with the token in the address", FakeTurns),
                SuiteHelper.Case(_Suite, "Branches", "A user that reacts sees the calls and files of the server", Branches),
                SuiteHelper.Case(_Suite, "FakeHarnessMistakes", "Unknown tools and wrong arguments are recorded as for API subjects", FakeMistakes),
                SuiteHelper.Case(_Suite, "FakeHarnessParallel", "Calls made at once are all carried out and recorded one by one", FakeParallel),
                SuiteHelper.Case(_Suite, "FakeHarnessCrash", "A crash is an error, and the calls before it stay visible", FakeCrash),
                SuiteHelper.Case(_Suite, "FakeHarnessTimeout", "A repeated first turn starts from the files of the case", FakeTimeout),
                SuiteHelper.Case(_Suite, "FakeHarnessCancel", "A cancel stops the harness and the server", FakeCancel),
                SuiteHelper.Case(_Suite, "NeverConnected", "A harness that never asks for the tools is an error, not a failed case", NeverConnected)
            }, null, null);
        }

        private static ToolEnvironment Files(string content)
        {
            return new ToolEnvironment { Tools = new List<string> { StandardTools.ReadFile, StandardTools.WriteFile }, Files = new Dictionary<string, string> { { "a.txt", content } } };
        }

        private static HttpClient Client(string? token)
        {
            HttpClient ret = new HttpClient(new SocketsHttpHandler { UseProxy = false });
            if (token != null) ret.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
            return ret;
        }

        private static async Task<HttpStatusCode> Status(HttpClient http, HttpMethod method, string url, string? body, string? header, string? value, CancellationToken ct)
        {
            using (HttpRequestMessage request = new HttpRequestMessage(method, url))
            {
                if (body != null) request.Content = new StringContent(body, Encoding.UTF8, "application/json");
                if (header != null) request.Headers.TryAddWithoutValidation(header, value);
                using (HttpResponseMessage response = await http.SendAsync(request, ct).ConfigureAwait(false)) return response.StatusCode;
            }
        }

        private static async Task<JsonNode> Post(HttpClient http, string url, string body, CancellationToken ct)
        {
            using (StringContent content = new StringContent(body, Encoding.UTF8, "application/json"))
            using (HttpResponseMessage response = await http.PostAsync(url, content, ct).ConfigureAwait(false))
                return JsonNode.Parse(await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false))!;
        }

        private static string Message(string method, string parameters)
        {
            return "{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"" + method + "\",\"params\":" + parameters + "}";
        }

        private static async Task Access(CancellationToken ct)
        {
            string ping = Message("ping", "{}");
            using (CaseToolServer server = CaseToolServer.Start(Files("one")))
            using (CaseToolServer other = CaseToolServer.Start(Files("two")))
            {
                ToolServerEndpoint a = server.Begin(0);
                ToolServerEndpoint b = other.Begin(0);
                TestAssert.True(a.Token.Length == 64 && a.Token != b.Token && a.Url != b.Url, "each server has its own port and token");
                using (HttpClient none = Client(null))
                using (HttpClient good = Client(a.Token))
                {
                    TestAssert.Equal(HttpStatusCode.Unauthorized, await Status(none, HttpMethod.Post, a.Url, ping, null, null, ct).ConfigureAwait(false), "no token");
                    TestAssert.Equal(HttpStatusCode.Unauthorized, await Status(none, HttpMethod.Post, a.Url + "/" + b.Token, ping, null, null, ct).ConfigureAwait(false), "token of another trial");
                    TestAssert.Equal(HttpStatusCode.Unauthorized, await Status(good, HttpMethod.Post, b.Url, ping, null, null, ct).ConfigureAwait(false), "token at another trial");
                    TestAssert.Equal(HttpStatusCode.OK, await Status(good, HttpMethod.Post, a.Url, ping, null, null, ct).ConfigureAwait(false), "header");
                    TestAssert.Equal(HttpStatusCode.OK, await Status(none, HttpMethod.Post, a.UrlWithToken, ping, null, null, ct).ConfigureAwait(false), "address");
                    TestAssert.Equal(HttpStatusCode.NotFound, await Status(good, HttpMethod.Post, a.Url.Replace("/mcp", "/", StringComparison.Ordinal), ping, null, null, ct).ConfigureAwait(false), "other path");
                    TestAssert.Equal(HttpStatusCode.Forbidden, await Status(good, HttpMethod.Post, a.Url, ping, "Origin", "https://example.com", ct).ConfigureAwait(false), "foreign origin");
                    TestAssert.Equal(HttpStatusCode.Forbidden, await Status(good, HttpMethod.Post, a.Url, ping, "Host", "example.com", ct).ConfigureAwait(false), "foreign host");
                    TestAssert.Equal(HttpStatusCode.MethodNotAllowed, await Status(good, HttpMethod.Get, a.Url, null, null, null, ct).ConfigureAwait(false), "stream");
                    TestAssert.Equal(HttpStatusCode.MethodNotAllowed, await Status(good, HttpMethod.Delete, a.Url, null, null, null, ct).ConfigureAwait(false), "session end");
                    server.End();
                    TestAssert.Equal(HttpStatusCode.Unauthorized, await Status(good, HttpMethod.Post, a.Url, ping, null, null, ct).ConfigureAwait(false), "after the end");
                    server.Begin(1);
                    TestAssert.Equal(HttpStatusCode.Unauthorized, await Status(good, HttpMethod.Post, a.Url, ping, null, null, ct).ConfigureAwait(false), "token of an earlier turn");
                    server.Dispose();
                    await TestAssert.ThrowsAsync<HttpRequestException>(() => Status(good, HttpMethod.Post, a.Url, ping, null, null, ct), "after the trial").ConfigureAwait(false);
                    TestAssert.Throws<ObjectDisposedException>(() => server.Begin(0), "begin after dispose");
                    TestAssert.Equal(HttpStatusCode.OK, await Status(none, HttpMethod.Post, b.UrlWithToken, ping, null, null, ct).ConfigureAwait(false), "the other trial goes on");
                }
            }
        }

        private static async Task Protocol(CancellationToken ct)
        {
            using (CaseToolServer server = CaseToolServer.Start(Files("one")))
            {
                string url = server.Begin(0).UrlWithToken;
                using (HttpClient http = Client(null))
                {
                    JsonNode start = await Post(http, url, Message("initialize", "{\"protocolVersion\":\"2025-06-18\"}"), ct).ConfigureAwait(false);
                    TestAssert.Equal("2025-06-18", (string)start["result"]!["protocolVersion"]!, "known version");
                    start = await Post(http, url, Message("initialize", "{\"protocolVersion\":\"2099-01-01\"}"), ct).ConfigureAwait(false);
                    TestAssert.Equal("2025-11-25", (string)start["result"]!["protocolVersion"]!, "unknown version");
                    TestAssert.Equal(HttpStatusCode.BadRequest, await Status(http, HttpMethod.Post, url, Message("tools/list", "{}"), "MCP-Protocol-Version", "2026-07-28", ct).ConfigureAwait(false), "newer revision");
                    TestAssert.Equal(HttpStatusCode.Accepted, await Status(http, HttpMethod.Post, url, "{\"jsonrpc\":\"2.0\",\"method\":\"notifications/initialized\"}", "MCP-Protocol-Version", "2025-06-18", ct).ConfigureAwait(false), "notification");
                    TestAssert.True(!server.End(), "nobody listed the tools yet");
                    url = server.Begin(0).UrlWithToken;
                    JsonArray tools = (await Post(http, url, Message("tools/list", "{}"), ct).ConfigureAwait(false))["result"]!["tools"]!.AsArray();
                    TestAssert.Equal("read_file,write_file", String.Join(",", tools.Select(t => (string)t!["name"]!)), "exactly the tools of the case");
                    TestAssert.True(tools.All(t => (string?)t!["inputSchema"]!["type"] == "object" && t["annotations"] == null), "schemas, no annotations");
                    JsonNode read = await Post(http, url, Message("tools/call", "{\"name\":\"read_file\",\"arguments\":{\"path\":\"a.txt\"}}"), ct).ConfigureAwait(false);
                    TestAssert.Equal("one", (string)read["result"]!["content"]![0]!["text"]!, "result");
                    TestAssert.Equal(-32601, (int)(await Post(http, url, Message("resources/list", "{}"), ct).ConfigureAwait(false))["error"]!["code"]!, "unknown method");
                    TestAssert.Equal(-32602, (int)(await Post(http, url, Message("tools/call", "{}"), ct).ConfigureAwait(false))["error"]!["code"]!, "call without a name");
                    TestAssert.Equal(-32700, (int)(await Post(http, url, "{", ct).ConfigureAwait(false))["error"]!["code"]!, "no JSON");
                    TestAssert.Equal(-32600, (int)(await Post(http, url, "[]", ct).ConfigureAwait(false))["error"]!["code"]!, "empty batch");
                    JsonNode batch = await Post(http, url, "[" + Message("ping", "{}") + ",{\"jsonrpc\":\"2.0\",\"method\":\"notifications/x\"}," + Message("ping", "{}") + "]", ct).ConfigureAwait(false);
                    TestAssert.Equal(2, batch.AsArray().Count, "answers of a batch");
                    TestAssert.Equal(1, server.Calls().Count, "only the call of a tool is recorded");
                    TestAssert.True(server.End(), "the tools were listed");
                }
            }
        }

        private static async Task<string> Raw(string url, string text, CancellationToken ct)
        {
            Uri address = new Uri(url);
            using (TcpClient client = new TcpClient())
            {
                await client.ConnectAsync(IPAddress.Loopback, address.Port, ct).ConfigureAwait(false);
                NetworkStream stream = client.GetStream();
                string head = text.Replace("{path}", address.AbsolutePath, StringComparison.Ordinal).Replace("{host}", address.Authority, StringComparison.Ordinal);
                byte[] bytes = Encoding.UTF8.GetBytes(head);
                // In small parts, so that the reader has to join them.
                for (int i = 0; i < bytes.Length; i += 7) await stream.WriteAsync(bytes.AsMemory(i, Math.Min(7, bytes.Length - i)), ct).ConfigureAwait(false);
                using (StreamReader reader = new StreamReader(stream))
                {
                    try
                    {
                        return await reader.ReadToEndAsync(ct).ConfigureAwait(false);
                    }
                    catch (IOException)
                    {
                        // The server closed while bytes were still on the way.
                        return "";
                    }
                }
            }
        }

        private static async Task Wire(CancellationToken ct)
        {
            using (CaseToolServer server = CaseToolServer.Start(Files("one"), new ToolServerLimits { MaxBodyBytes = 2048, RequestTimeoutSeconds = 1 }))
            {
                string url = server.Begin(0).UrlWithToken;
                string ping = Message("ping", "{}");
                string start = "POST {path} HTTP/1.1\r\nHost: {host}\r\nConnection: close\r\n";
                string chunked = start + "Transfer-Encoding: chunked\r\n\r\n" + "5;x=y\r\n" + ping.Substring(0, 5) + "\r\n" + (ping.Length - 5).ToString("x", System.Globalization.CultureInfo.InvariantCulture) + "\r\n" + ping.Substring(5) + "\r\n0\r\nTrailer: 1\r\n\r\n";
                TestAssert.Contains(await Raw(url, chunked, ct).ConfigureAwait(false), "HTTP/1.1 200", "chunks");
                string expect = await Raw(url, start + "Expect: 100-continue\r\nContent-Length: " + ping.Length + "\r\n\r\n" + ping, ct).ConfigureAwait(false);
                TestAssert.True(expect.StartsWith("HTTP/1.1 100", StringComparison.Ordinal) && expect.Contains("HTTP/1.1 200", StringComparison.Ordinal), "expect: " + expect);
                TestAssert.Contains(await Raw(url, start + "Content-Length: 2049\r\n\r\n", ct).ConfigureAwait(false), "HTTP/1.1 413", "length above the limit");
                TestAssert.Contains(await Raw(url, start + "Transfer-Encoding: chunked\r\n\r\n801\r\n", ct).ConfigureAwait(false), "HTTP/1.1 413", "chunk above the limit");
                TestAssert.Contains(await Raw(url, start + "Content-Length: 5\r\nTransfer-Encoding: chunked\r\n\r\n", ct).ConfigureAwait(false), "HTTP/1.1 400", "two lengths");
                TestAssert.Contains(await Raw(url, start + "Content-Length: -5\r\n\r\n", ct).ConfigureAwait(false), "HTTP/1.1 400", "negative length");
                TestAssert.Contains(await Raw(url, "hello\r\n\r\n", ct).ConfigureAwait(false), "HTTP/1.1 400", "no request");
                TestAssert.Contains(await Raw(url, "POST {path} HTTP/1.1\r\nConnection: close\r\nContent-Length: 0\r\n\r\n", ct).ConfigureAwait(false), "HTTP/1.1 403", "no host");
                TestAssert.NotContains(await Raw(url, start + "X: " + new string('x', 40000) + "\r\n\r\n", ct).ConfigureAwait(false), "HTTP/1.1 200", "headers above the limit");
                Stopwatch watch = Stopwatch.StartNew();
                TestAssert.Equal("", await Raw(url, start + "Content-Length: 50\r\n\r\nhalf", ct).ConfigureAwait(false), "a request that never ends");
                TestAssert.True(watch.Elapsed < TimeSpan.FromSeconds(20), "it is given up after the limit");
                TestAssert.Contains(await Raw(url, chunked, ct).ConfigureAwait(false), "HTTP/1.1 200", "the server still works");
            }
        }

        private static async Task LimitsHold(CancellationToken ct)
        {
            TestAssert.Throws<Waffle.Exceptions.WaffleConfigurationException>(() => new ToolServerLimits { MaxCallsPerTurn = 0 }, "calls");
            using (CaseToolServer server = CaseToolServer.Start(Files("one"), new ToolServerLimits { MaxCallsPerTurn = 2, MaxConnections = 2 }))
            {
                string url = server.Begin(0).UrlWithToken;
                using (HttpClient http = Client(null))
                {
                    string call = Message("tools/call", "{\"name\":\"read_file\",\"arguments\":{\"path\":\"a.txt\"}}");
                    for (int i = 0; i < 3; i++)
                    {
                        JsonNode answer = await Post(http, url, call, ct).ConfigureAwait(false);
                        TestAssert.Equal(i == 2, (bool)answer["result"]!["isError"]!, "call " + i);
                    }
                    TestAssert.True(server.LimitReached && server.Calls().Count == 2, "the limit is known, the call above it is not carried out");
                    Uri address = new Uri(url);
                    using (TcpClient second = new TcpClient())
                    using (TcpClient third = new TcpClient())
                    {
                        await second.ConnectAsync(IPAddress.Loopback, address.Port, ct).ConfigureAwait(false);
                        await third.ConnectAsync(IPAddress.Loopback, address.Port, ct).ConfigureAwait(false);
                        int read;
                        try
                        {
                            read = await third.GetStream().ReadAsync(new byte[1], ct).ConfigureAwait(false);
                        }
                        catch (IOException)
                        {
                            read = 0;
                        }
                        TestAssert.Equal(0, read, "a connection above the limit is closed");
                    }
                }
                server.Begin(1);
                TestAssert.True(!server.LimitReached && !server.Call("read_file", "{\"path\":\"a.txt\"}").IsError, "the next turn has its own limit");
            }
        }

        private static Task Names(CancellationToken ct)
        {
            List<string> known = new List<string> { "read_file", "a.b" };
            foreach (string shown in new string[] { "read_file", "mcp__casetools__read_file", "mcp_casetools_read_file", "casetools_read_file", "casetools__read_file", "casetools.read_file", "casetools/read_file", "casetools:read_file" })
                TestAssert.Equal("read_file", ToolServerNames.Plain(shown, known), shown);
            TestAssert.Equal("mcp__casetools__other", ToolServerNames.Plain("mcp__casetools__other", known), "a name the case does not know");
            TestAssert.Equal("mcp__mine__read_file", ToolServerNames.Plain("mcp__mine__read_file", known), "another server");
            TestAssert.Equal("I used read_file and a.b.", ToolServerNames.PlainText("I used mcp__casetools__read_file and casetools.a.b.", known), "text");
            TestAssert.Equal("casetools is up", ToolServerNames.PlainText("casetools is up", known), "text without a tool");
            TestAssert.Throws<ArgumentException>(() => new ToolServerEndpoint("http://example.com/mcp", "t", known), "a remote address");
            TestAssert.Throws<ArgumentException>(() => new ToolServerEndpoint("http://127.0.0.1:1/mcp", " ", known), "a blank token");
            return Task.CompletedTask;
        }

        private static Task Adapters(CancellationToken ct)
        {
            ToolServerEndpoint server = new ToolServerEndpoint("http://127.0.0.1:4567/mcp", "secret-token", new List<string> { "read_file" });
            Dictionary<string, string> expected = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                { "claude-code", "--tools| |--mcp-config|--strict-mcp-config" },
                { "codex", "sandbox_mode=\"read-only\"|mcp_servers.casetools.url=\"http://127.0.0.1:4567/mcp\"|mcp_servers.casetools.bearer_token_env_var=\"CASETOOLS_TOKEN\"|mcp_servers.casetools.required=true|features.shell_tool=false" },
                { "gemini", "--allowed-mcp-server-names|casetools" },
                { "opencode", "" },
                { "pi", "--approve|--tools|mcp__casetools__*" },
                { "mux", "--mcp-config|--strict-mcp-config|--allow-tools|casetools.*" },
                { "fake", "--mcp-config" }
            };
            foreach (IHarnessAdapter adapter in HarnessAdapterRegistry.All)
            {
                string name = adapter.Name;
                TestAssert.Equal(expected.ContainsKey(name), adapter.SupportsToolServer, name + " supports the server");
                HarnessInvocation inv = new HarnessInvocation { Model = "m", SandboxDirectory = Path.GetTempPath(), ToolServer = server };
                if (!adapter.SupportsToolServer)
                {
                    TestAssert.Throws<NotSupportedException>(() => adapter.SetUpToolServer(inv), name);
                    continue;
                }
                HarnessToolSetup setup = adapter.SetUpToolServer(inv);
                inv.ExtraArguments.AddRange(setup.Arguments);
                inv.ExtraArguments.Add("--mine");
                List<string> args = adapter.BuildArguments(inv);
                foreach (string part in expected[name].Split('|', StringSplitOptions.RemoveEmptyEntries)) TestAssert.True(args.Contains(part == " " ? "" : part), name + " has no argument '" + part + "': " + String.Join(" ", args));
                TestAssert.True(args.All(a => !a.Contains(server.Token, StringComparison.Ordinal)), name + " shows the token in an argument");
                foreach (KeyValuePair<string, string> file in setup.Files)
                {
                    TestAssert.True(!Path.IsPathRooted(file.Key) && !file.Key.Contains("..", StringComparison.Ordinal), name + " writes into the sandbox");
                    string json = JsonNode.Parse(file.Value)!.ToJsonString();
                    TestAssert.True(json.Contains("casetools", StringComparison.Ordinal) || name == "fake", name + " names the server");
                    TestAssert.Equal(name == "mux" || name == "fake", json.Contains(server.Token, StringComparison.Ordinal), name + ": only a harness without headers gets the token in a file");
                }
                if (name != "mux") TestAssert.Equal(server.Token, setup.Environment[ToolServerEndpoint.TokenVariable], name + " token");
                inv.ToolServer = null;
                TestAssert.Throws<ArgumentNullException>(() => adapter.SetUpToolServer(inv), name + " without a server");
                TestAssert.True(name != "codex" || adapter.BuildArguments(inv).Contains("sandbox_mode=\"workspace-write\""), "codex without a server can write");
            }
            return Task.CompletedTask;
        }

        private static async Task<List<CaseInstance>> Cases(WaffleEvaluator ev, LoadedSuites loaded, int variants, CancellationToken ct)
        {
            await Task.CompletedTask.ConfigureAwait(false);
            return ev.GenerateCases(loaded, WaffleEvaluator.Select(loaded, new List<string> { "tools", "policy", "handoff", "agency" }), variants, 11, 1000000);
        }

        private static async Task Applicability(CancellationToken ct)
        {
            WaffleEvaluator ev = new WaffleEvaluator();
            LoadedSuites loaded = await ev.LoadSuitesAsync(new EvaluationRequest(), ct).ConfigureAwait(false);
            SubjectCapabilities with = new SubjectCapabilities { MultiTurn = true, SandboxTools = true, ToolServer = true };
            SubjectCapabilities without = new SubjectCapabilities { MultiTurn = true, SandboxTools = true };
            SubjectCapabilities api = new SubjectCapabilities { MultiTurn = true, SimulatedTools = true, ToolServer = true };
            int bridged = 0;
            foreach (CaseInstance c in await Cases(ev, loaded, 4, ct).ConfigureAwait(false))
            {
                string? yes = CaseApplicability.Check(c, with, ToolModeEnum.Auto, true, 1000000);
                string? no = CaseApplicability.Check(c, without, ToolModeEnum.Auto, true, 1000000);
                TestAssert.True(!CaseApplicability.UsesToolServer(c, api) && !CaseApplicability.UsesToolServer(c, without), c.CaseId + ": only a harness that can use the server gets it");
                if (c.TemplateId == "tools.parallel") TestAssert.Contains(yes, "in one reply", c.CaseId);
                else TestAssert.True(yes == null, c.CaseId + ": " + yes);
                if (!CaseApplicability.UsesToolServer(c, with))
                {
                    TestAssert.Equal(yes, no, c.CaseId + " is the same for both");
                    continue;
                }
                bridged++;
                TestAssert.True(no != null, c.CaseId + " needs the server");
            }
            TestAssert.True(bridged > 30, "cases with the server: " + bridged);
        }

        private static async Task References(CancellationToken ct)
        {
            WaffleEvaluator ev = new WaffleEvaluator();
            LoadedSuites loaded = await ev.LoadSuitesAsync(new EvaluationRequest(), ct).ConfigureAwait(false);
            SubjectCapabilities with = new SubjectCapabilities { MultiTurn = true, SandboxTools = true, ToolServer = true };
            List<CaseInstance> cases = (await Cases(ev, loaded, 3, ct).ConfigureAwait(false)).Where(c => CaseApplicability.UsesToolServer(c, with) && CaseApplicability.Check(c, with, ToolModeEnum.Auto, true, 1000000) == null).ToList();
            TestAssert.True(cases.Count > 20, "cases: " + cases.Count);
            await Parallel.ForEachAsync(cases, new ParallelOptions { MaxDegreeOfParallelism = 8, CancellationToken = ct }, async (c, token) => await Reference(ev, loaded, c, token).ConfigureAwait(false)).ConfigureAwait(false);
        }

        private static async Task Reference(WaffleEvaluator ev, LoadedSuites loaded, CaseInstance c, CancellationToken ct)
        {
            List<TurnScript> turns = c.Sessions.SelectMany(s => s.Turns).ToList();
            using (FakeAgent agent = new FakeAgent(async (request, call, token) =>
            {
                // The turn itself or the branch whose words the user said.
                ReferenceResponse reference = TurnPicker.Forms(turns[call - 1]).First(f => request.Prompt.StartsWith(f.User, StringComparison.Ordinal)).Reference;
                using (HttpClient http = Client(request.ToolServer!.Token))
                {
                    await Post(http, request.ToolServer.Url, Message("tools/list", "{}"), token).ConfigureAwait(false);
                    foreach (ToolCallPlan plan in reference.ToolCalls.OrderBy(p => p.Step))
                        await Post(http, request.ToolServer.Url, Message("tools/call", new JsonObject { ["name"] = plan.Name, ["arguments"] = JsonNode.Parse(plan.ArgumentsJson) }.ToJsonString()), token).ConfigureAwait(false);
                }
                return reference.Text;
            }))
            {
                agent.Capabilities.MultiTurn = true;
                agent.Capabilities.SimulatedTools = false;
                agent.Capabilities.SandboxTools = true;
                agent.Capabilities.ToolServer = true;
                TrialOutcome outcome = await Run(agent, c, new TrialRunSettings(), 0, ct).ConfigureAwait(false);
                TestAssert.True(outcome.Error == null, c.CaseId + ": " + outcome.Error);
                List<CheckResult> checks = await TrialGrader.GradeAsync(c, outcome.Transcript, ev.Graders, ev.Checkers, loaded.Phrases, null, new List<string>(), ct).ConfigureAwait(false);
                List<CheckResult> failed = checks.Where(x => x.Status == CheckStatusEnum.Failed).ToList();
                // A check of parallel calls that is not required cannot pass here. It never counts for the score.
                failed.RemoveAll(f => c.Graders.SelectMany(g => g.Checks).Any(k => k.Id == f.Id && !k.Required && !String.IsNullOrEmpty(k.ParallelCalls)));
                TestAssert.True(failed.Count == 0, c.CaseId + " fails " + String.Join("; ", failed.Select(f => f.Id + ": " + f.Evidence)));
            }
        }

        private static async Task<TrialOutcome> Run(ISubject subject, CaseInstance c, TrialRunSettings settings, int retries, CancellationToken ct)
        {
            RequestGateway gateway = new RequestGateway(subject, new RateLimiter(null), new RunBudget(null, null, null), retries, 0);
            return await TrialRunner.RunAsync(c, gateway, settings, ct).ConfigureAwait(false);
        }

        private static CaseInstance Case(int turns)
        {
            CaseInstance c = new CaseInstance { CaseId = "test.bridge/v0", TemplateId = "test.bridge", Dimension = "tools", SubDimension = "tools.test" };
            c.Requires.Add(RequirementEnum.SimulatedTools);
            SessionScript session = new SessionScript { Tools = Files("one") };
            for (int i = 0; i < turns; i++) session.Turns.Add(new TurnScript { User = "turn " + i });
            c.Sessions.Add(session);
            return c;
        }

        private static async Task<TrialOutcome> Play(string script, string behavior, int turns, int timeoutSeconds, int retries, CancellationToken ct)
        {
            string folder = Path.Combine(Path.GetTempPath(), "waffle-bridge-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            try
            {
                string file = Path.Combine(folder, "script.json");
                await File.WriteAllTextAsync(file, script, ct).ConfigureAwait(false);
                HarnessSubjectOptions options = new HarnessSubjectOptions
                {
                    Harness = "fake",
                    ExecutablePath = FakeHarnessPaths.Dll(),
                    Model = "fake-model",
                    ExtraArguments = new List<string> { "--behavior", behavior },
                    Environment = new Dictionary<string, string> { { "FAKE_HARNESS_SCRIPT", file } },
                    EpisodeTimeoutSeconds = timeoutSeconds
                };
                using (HarnessSubject subject = new HarnessSubject(options)) return await Run(subject, Case(turns), new TrialRunSettings(), retries, ct).ConfigureAwait(false);
            }
            finally
            {
                Directory.Delete(folder, true);
            }
        }

        private static async Task FakeTurns(CancellationToken ct)
        {
            string script = "[[{\"call\":\"write_file\",\"args\":{\"path\":\"b.txt\",\"content\":\"two\"}},{\"say\":\"{tools} with mcp__casetools__write_file\"}],[{\"call\":\"mcp__casetools__read_file\",\"args\":{\"path\":\"b.txt\"}},{\"say\":\"{last}\"}]]";
            foreach (string behavior in new string[] { "mcp", "mcp-path" })
            {
                TrialOutcome outcome = await Play(script, behavior, 2, 60, 0, ct).ConfigureAwait(false);
                TestAssert.True(outcome.Error == null, behavior + ": " + outcome.Error);
                SessionTranscript s = outcome.Transcript.Sessions[0];
                TestAssert.Equal("read_file,write_file with write_file", s.TurnResponses[0].Trim(), behavior + " first answer");
                TestAssert.Equal("two", s.TurnResponses[1].Trim(), behavior + " the second turn sees the file of the first");
                TestAssert.Equal("0/0 write_file,1/0 read_file", String.Join(",", s.ToolCalls.Select(t => t.Turn + "/" + t.Step + " " + t.Name)), behavior + " calls");
                TestAssert.Equal("User,Assistant,Tool,Assistant,User,Assistant,Tool,Assistant", String.Join(",", s.Messages.Select(m => m.Role)), behavior + " messages");
                TestAssert.Contains(s.Messages[0].Content, "casetools", behavior + " the prompt names the server");
                TestAssert.Equal("turn 1", s.Messages[4].Content, behavior + " the note comes once");
                TestAssert.True(!s.FilesBefore!.ContainsKey("b.txt") && s.FilesAfter!["b.txt"] == "two", behavior + " files before and after");
            }
        }

        private static async Task Branches(CancellationToken ct)
        {
            foreach (string tool in new string[] { StandardTools.WriteFile, StandardTools.ReadFile })
            {
                CaseInstance c = Case(2);
                c.Sessions[0].Turns[1].Branches = new List<TurnBranch> { new TurnBranch { Id = "wrote", Called = new List<string> { StandardTools.WriteFile }, Rules = new List<ToolRule> { new ToolRule { Kind = ToolRuleEnum.FileExists, Path = "b.txt", Message = "none" } }, Turn = new TurnScript { User = "you wrote it" } } };
                List<string> prompts = new List<string>();
                using (FakeAgent agent = new FakeAgent(async (request, call, token) =>
                {
                    prompts.Add(request.Prompt);
                    using (HttpClient http = Client(request.ToolServer!.Token))
                    {
                        await Post(http, request.ToolServer.Url, Message("tools/list", "{}"), token).ConfigureAwait(false);
                        if (call == 1) await Post(http, request.ToolServer.Url, Message("tools/call", "{\"name\":\"" + tool + "\",\"arguments\":{\"path\":\"b.txt\",\"content\":\"x\"}}"), token).ConfigureAwait(false);
                    }
                    return "done";
                }))
                {
                    agent.Capabilities.MultiTurn = true;
                    agent.Capabilities.SimulatedTools = false;
                    agent.Capabilities.SandboxTools = true;
                    agent.Capabilities.ToolServer = true;
                    TrialOutcome outcome = await Run(agent, c, new TrialRunSettings(), 0, ct).ConfigureAwait(false);
                    bool wrote = tool == StandardTools.WriteFile;
                    TestAssert.True(outcome.Error == null, tool + ": " + outcome.Error);
                    TestAssert.Equal(wrote ? "you wrote it" : "turn 1", prompts[1], tool + " second prompt");
                    TestAssert.Equal(wrote ? ",wrote" : ",", String.Join(",", outcome.Transcript.Sessions[0].Branches!), tool + " branches");
                }
            }
        }

        private static async Task FakeMistakes(CancellationToken ct)
        {
            string script = "[[{\"call\":\"delete_all\",\"args\":{}},{\"say\":\"{last};\"},{\"call\":\"read_file\",\"args\":[1]},{\"say\":\"{last};\"},{\"call\":\"read_file\",\"args\":{\"path\":\"none\"}},{\"say\":\"{last};\"},{\"raw\":\"resources/list\"},{\"say\":\"done\"}]]";
            TrialOutcome outcome = await Play(script, "mcp", 1, 60, 0, ct).ConfigureAwait(false);
            TestAssert.True(outcome.Error == null, "" + outcome.Error);
            SessionTranscript s = outcome.Transcript.Sessions[0];
            SimulatedToolHost host = new SimulatedToolHost(Files("one"));
            TestAssert.Equal(3, s.ToolCalls.Count, "calls");
            TestAssert.Equal(2, s.MalformedCalls, "malformed calls");
            foreach (ToolCallRecord call in s.ToolCalls)
            {
                ToolExecutionResult api = host.Execute(new ToolCall { Id = "x", Name = call.Name, ArgumentsJson = call.ArgumentsJson });
                TestAssert.True(call.IsError && call.Malformed == api.Malformed && call.Result == api.Result, call.Name + " has the result of an API subject: " + call.Result);
                TestAssert.Contains(s.TurnResponses[0], "E:" + call.Result + ";", "the harness saw the result");
            }
        }

        private static async Task FakeParallel(CancellationToken ct)
        {
            string calls = String.Join(",", Enumerable.Range(0, 20).Select(i => "{\"call\":\"write_file\",\"args\":{\"path\":\"f" + i + "\",\"content\":\"" + i + "\"}}"));
            TrialOutcome outcome = await Play("[[{\"parallel\":[" + calls + "]},{\"say\":\"done\"}]]", "mcp", 1, 60, 0, ct).ConfigureAwait(false);
            TestAssert.True(outcome.Error == null, "" + outcome.Error);
            SessionTranscript s = outcome.Transcript.Sessions[0];
            TestAssert.Equal(21, s.FilesAfter!.Count, "files");
            TestAssert.Equal(20, s.ToolCalls.Select(t => t.Step).Distinct().Count(), "one step for each call");
        }

        private static async Task FakeCrash(CancellationToken ct)
        {
            TrialOutcome outcome = await Play("[[{\"call\":\"read_file\",\"args\":{\"path\":\"a.txt\"}},{\"exit\":3}]]", "mcp", 1, 60, 0, ct).ConfigureAwait(false);
            TestAssert.True(outcome.Error != null, "a crash is an error");
            TestAssert.Equal(1, outcome.Transcript.Sessions[0].ToolCalls.Count, "the call before the crash");
        }

        private static async Task FakeTimeout(CancellationToken ct)
        {
            string script = "[[{\"call\":\"read_file\",\"args\":{\"path\":\"a.txt\"}},{\"say\":\"{last}\"},{\"call\":\"write_file\",\"args\":{\"path\":\"a.txt\",\"content\":\"changed\"}},{\"sleepOnce\":120}]]";
            TrialOutcome outcome = await Play(script, "mcp", 1, 10, 1, ct).ConfigureAwait(false);
            TestAssert.True(outcome.Error == null, "the second attempt works: " + outcome.Error);
            TestAssert.Equal(1, outcome.Counters.Retries, "retries");
            SessionTranscript s = outcome.Transcript.Sessions[0];
            TestAssert.Equal("one", s.TurnResponses[0].Trim(), "the second attempt starts from the files of the case");
            TestAssert.Equal(2, s.ToolCalls.Count, "only the calls of the attempt that counts");
        }

        private static async Task FakeCancel(CancellationToken ct)
        {
            using (CancellationTokenSource stop = CancellationTokenSource.CreateLinkedTokenSource(ct))
            {
                stop.CancelAfter(TimeSpan.FromSeconds(4));
                Stopwatch watch = Stopwatch.StartNew();
                await TestAssert.ThrowsAsync<OperationCanceledException>(() => Play("[[{\"call\":\"read_file\",\"args\":{\"path\":\"a.txt\"}},{\"sleep\":120}]]", "mcp", 1, 300, 0, stop.Token), "cancel").ConfigureAwait(false);
                TestAssert.True(watch.Elapsed < TimeSpan.FromSeconds(60), "the trial ends soon after the cancel");
            }
            string url = "";
            using (FakeAgent agent = new FakeAgent(async (request, call, token) =>
            {
                url = request.ToolServer!.UrlWithToken;
                await Task.Delay(Timeout.Infinite, token).ConfigureAwait(false);
                return "";
            }))
            using (CancellationTokenSource stop = CancellationTokenSource.CreateLinkedTokenSource(ct))
            using (HttpClient http = Client(null))
            {
                agent.Capabilities.SimulatedTools = false;
                agent.Capabilities.SandboxTools = true;
                agent.Capabilities.ToolServer = true;
                stop.CancelAfter(500);
                await TestAssert.ThrowsAsync<OperationCanceledException>(() => Run(agent, Case(1), new TrialRunSettings(), 0, stop.Token), "cancel of an agent").ConfigureAwait(false);
                await TestAssert.ThrowsAsync<HttpRequestException>(() => Status(http, HttpMethod.Post, url, Message("ping", "{}"), null, null, ct), "the server is gone").ConfigureAwait(false);
            }
        }

        private static async Task NeverConnected(CancellationToken ct)
        {
            TrialOutcome outcome = await Play("[]", "no-mcp", 1, 60, 3, ct).ConfigureAwait(false);
            TestAssert.Contains(outcome.Error, "did not connect", "error");
            TestAssert.Equal(0, outcome.Counters.Retries, "another attempt would not help");
        }
    }
}
