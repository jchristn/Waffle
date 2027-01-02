namespace Test.Shared.Subjects
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Net.Http;
    using System.Text.Json.Nodes;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Hosting;
    using Test.Shared.KnownFlaw;
    using Test.Shared.Runner;
    using Test.Shared.Stub;
    using Touchstone.Core;
    using Waffle;
    using Waffle.Cases;
    using Waffle.Configuration;
    using Waffle.Exceptions;
    using Waffle.Execution;
    using Waffle.Hosting;
    using Waffle.Performance;
    using Waffle.Reporting;
    using Waffle.Runner.Execution;
    using Waffle.Runner.Protocol;
    using Waffle.Runner.Security;
    using Waffle.Subjects;
    using Waffle.Subjects.Api;

    /// <summary>
    /// Ollama's own API behind a gateway that passes nothing else, and the rule that chooses between the two APIs of Ollama.
    /// </summary>
    public static class OllamaNativeTests
    {
        private const string _Suite = "Subjects-OllamaNative";
        private const string _Prefix = "/v1.0/api/some-name";
        private const string _Key = "sk-gateway-SECRET-4242";
        private const string _Done = "{\"model\":\"m\",\"message\":{\"role\":\"assistant\",\"content\":\"\"},\"done\":true,\"done_reason\":\"stop\",\"prompt_eval_count\":11,\"eval_count\":7}\n";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Ollama's own API", new List<TestCaseDescriptor>
            {
                SuiteHelper.Case(_Suite, "Rule", "The path of the endpoint chooses the API, and the chosen address chooses the same again", RuleAsync),
                SuiteHelper.Case(_Suite, "CompatibleUnchanged", "A root endpoint and a /v1 endpoint send the same bytes as before", CompatibleUnchangedAsync),
                SuiteHelper.Case(_Suite, "Forms", "Every form of a gateway address reaches the chat and the list", FormsAsync),
                SuiteHelper.Case(_Suite, "Body", "Messages, tools and options have the documented form", BodyAsync),
                SuiteHelper.Case(_Suite, "Think", "Reasoning efforts mean the same as with the OpenAI-compatible API", ThinkAsync),
                SuiteHelper.Case(_Suite, "Chat", "Text, thinking, calls, usage and the finish reason, streamed and complete", ChatAsync),
                SuiteHelper.Case(_Suite, "ToolLoop", "Several calls without ids, their results by name, and the thinking before them", ToolLoopAsync),
                SuiteHelper.Case(_Suite, "ServerIds", "Ids that the server gave go back to it, and broken arguments become an object", ServerIdsAsync),
                SuiteHelper.Case(_Suite, "FinishReasons", "done_reason maps to the finish reasons in use", FinishReasonsAsync),
                SuiteHelper.Case(_Suite, "Timings", "Parts of a stream are timed by kind", TimingsAsync),
                SuiteHelper.Case(_Suite, "ContentTypes", "Lines called application/json are a stream, and one document is not", ContentTypesAsync),
                SuiteHelper.Case(_Suite, "ErrorsBefore", "Errors before the first piece are classified, and never show the key", ErrorsBeforeAsync),
                SuiteHelper.Case(_Suite, "ErrorsInside", "Errors within a stream, among them those that are the model's doing", ErrorsInsideAsync),
                SuiteHelper.Case(_Suite, "Cut", "A stream that ends early is incomplete and may be tried again, and nonsense is malformed", CutAsync),
                SuiteHelper.Case(_Suite, "Retries", "The gateway of a run tries a failed and a cut reply again", RetriesAsync),
                SuiteHelper.Case(_Suite, "StreamRefused", "In auto mode a refused stream is asked again without one", StreamRefusedAsync),
                SuiteHelper.Case(_Suite, "Lookups", "List, description and context window are asked below the path, with the key", LookupsAsync),
                SuiteHelper.Case(_Suite, "OnlyChatAndTags", "A gateway with only the chat and the list still gives a description", OnlyChatAndTagsAsync),
                SuiteHelper.Case(_Suite, "Perfect", "The Perfect model scores 1.0 through the gateway, also in tool use, streamed and not", PerfectAsync),
                SuiteHelper.Case(_Suite, "Performance", "Speed is measured from the stream", PerformanceAsync),
                SuiteHelper.Case(_Suite, "RunnerLists", "A runner lists the models of the gateway", RunnerListsAsync),
                SuiteHelper.Case(_Suite, "RunnerRuns", "A runner evaluates a model behind the gateway", RunnerRunsAsync)
            }, null, null);
        }

        private static StubModelServer Gateway(Func<StubRequest, StubReply>? responder)
        {
            return new StubModelServer(responder) { NativePrefix = _Prefix };
        }

        private static OllamaSubject Subject(string endpoint, HttpMessageHandler? handler = null)
        {
            return new OllamaSubject(new ApiSubjectOptions { Endpoint = new Uri(endpoint), Model = "m", ApiKey = _Key, TimeoutSeconds = 20, Transport = handler == null ? null : new HandlerTransport(handler) });
        }

        private static SubjectRequest Ask(StreamingModeEnum streaming = StreamingModeEnum.Off)
        {
            return new SubjectRequest { Streaming = streaming, CaptureContent = true, Messages = new List<ChatMessage> { new ChatMessage { Role = MessageRoleEnum.User, Content = "Hi" } } };
        }

        private static string Piece(string fields)
        {
            return "{\"model\":\"m\",\"created_at\":\"2026-12-31T10:00:00Z\",\"message\":{\"role\":\"assistant\"," + fields + "},\"done\":false}\n";
        }

        private static ScriptedHandler Scripted(string mediaType, params string[] pieces)
        {
            return new ScriptedHandler(n => ScriptedHandler.Reply(200, mediaType, pieces.Select(p => ScriptedChunk.Text(p, 20)).ToList()));
        }

        private static async Task<SubjectException> FailAsync(string mediaType, string[] pieces, CancellationToken ct)
        {
            using (ScriptedHandler h = Scripted(mediaType, pieces))
            using (OllamaSubject s = Subject("http://gateway.test:8900" + _Prefix, h))
                return await TestAssert.ThrowsAsync<SubjectException>(() => s.SendAsync(Ask(StreamingModeEnum.On), ct), String.Join("", pieces)).ConfigureAwait(false);
        }

        private static Task RuleAsync(CancellationToken ct)
        {
            Dictionary<string, string> expected = new Dictionary<string, string>
            {
                { "http://h:11434", "http://h:11434/v1" },
                { "http://h:11434/", "http://h:11434/v1" },
                { "http://h:11434/v1", "http://h:11434/v1" },
                { "http://h:11434/v1/", "http://h:11434/v1" },
                { "http://h/V1", "http://h/V1" },
                { "http://h/proxy/v1/", "http://h/proxy/v1" },
                { "http://h:8900/v1.0/api/some-name/", "http://h:8900/v1.0/api/some-name/api" },
                { "http://h:8900/v1.0/api/some-name", "http://h:8900/v1.0/api/some-name/api" },
                { "http://h:8900/v1.0/api/some-name/api", "http://h:8900/v1.0/api/some-name/api" },
                { "http://h:8900/v1.0/api/some-name/api//", "http://h:8900/v1.0/api/some-name/api" },
                { "http://h:11434/api", "http://h:11434/api" },
                { "http://h:11434/api/", "http://h:11434/api" },
                { "http://h/v1/team", "http://h/v1/team/api" },
                { "http://h/myv1", "http://h/myv1/api" },
                { "http://h/v1/api", "http://h/v1/api" },
                { "http://h/a%20b%2Fc/", "http://h/a%20b%2Fc/api" },
                { "https://h/ollama", "https://h/ollama/api" }
            };
            foreach (KeyValuePair<string, string> item in expected)
            {
                bool native = !item.Value.EndsWith("/v1", StringComparison.OrdinalIgnoreCase);
                foreach (string address in new string[] { item.Key, item.Value })
                    using (OllamaSubject s = Subject(address))
                    {
                        TestAssert.Equal(item.Value, s.Info.Endpoint, address);
                        TestAssert.Equal(native, s.UsesNativeApi, "API of " + address);
                    }
            }
            using (OllamaSubject s = new OllamaSubject(new ApiSubjectOptions { Model = "m" })) TestAssert.True(!s.UsesNativeApi, "the default endpoint");
            using (ISubject s = SubjectFactory.Create(new SubjectSpec { Provider = "openai", Endpoint = "http://h/ollama", Model = "m" }, n => null).Subject!)
                TestAssert.Equal("http://h/ollama", s.Info.Endpoint, "the rule is only for the provider ollama");
            return Task.CompletedTask;
        }

        private static async Task CompatibleUnchangedAsync(CancellationToken ct)
        {
            const string tail = "\"messages\":[{\"role\":\"system\",\"content\":\"Be brief.\"},{\"role\":\"user\",\"content\":\"Read.\"},{\"role\":\"assistant\",\"content\":null,"
                + "\"tool_calls\":[{\"id\":\"call_0\",\"type\":\"function\",\"function\":{\"name\":\"read_file\",\"arguments\":\"{\\u0022path\\u0022:\\u0022a\\u0022}\"}}],\"reasoning\":\"Plan.\"},"
                + "{\"role\":\"tool\",\"tool_call_id\":\"call_0\",\"name\":\"read_file\",\"content\":\"text\"}],"
                + "\"tools\":[{\"type\":\"function\",\"function\":{\"name\":\"read_file\",\"description\":\"Read a file.\",\"parameters\":{\"type\":\"object\"}}}],"
                + "\"temperature\":0.5,\"top_p\":0.9,\"max_tokens\":64,\"seed\":3,\"reasoning_effort\":\"low\",";
            using (StubModelServer server = new StubModelServer(r => StubReply.Text("ready")))
            {
                foreach (string address in new string[] { server.BaseUrl, server.BaseUrl + "/", server.BaseUrl + "/v1", server.BaseUrl + "/v1/" })
                    using (OllamaSubject s = Subject(address))
                    {
                        SubjectRequest r = Loop();
                        TestAssert.Equal("ready", (await s.SendAsync(r, ct).ConfigureAwait(false)).Content, address);
                        StubRequest sent = server.Requests.Last();
                        TestAssert.Equal("/v1/chat/completions", sent.Path, address);
                        TestAssert.Equal("{\"model\":\"m\"," + tail + "\"stream\":false}", sent.RawBody, address);
                        TestAssert.Equal("accept-encoding,authorization,content-length,content-type,host", String.Join(",", sent.Headers.Keys.OrderBy(k => k, StringComparer.Ordinal)), "headers of " + address);
                        TestAssert.Equal("{\"model\":\"m\"," + tail + "\"stream\":true,\"stream_options\":{\"include_usage\":true}}", s.BuildBody(r, true), "streamed, " + address);
                        await s.ListModelsAsync(ct).ConfigureAwait(false);
                        TestAssert.Equal("/v1/models", server.Requests.Last().Path, "list of " + address);
                    }
            }
        }

        // A conversation with everything that a request can hold. The kept reasoning is that of the OpenAI-compatible API.
        private static SubjectRequest Loop()
        {
            SubjectRequest r = new SubjectRequest { System = "Be brief." };
            r.Messages.Add(new ChatMessage { Role = MessageRoleEnum.User, Content = "Read." });
            r.Messages.Add(new ChatMessage { Role = MessageRoleEnum.Assistant, Content = "", ProviderContent = "[{\"reasoning\":\"Plan.\"}]", ToolCalls = new List<ToolCall> { new ToolCall { Id = "call_0", Name = "read_file", ArgumentsJson = "{\"path\":\"a\"}" } } });
            r.Messages.Add(new ChatMessage { Role = MessageRoleEnum.Tool, Content = "text", ToolCallId = "call_0", Name = "read_file" });
            r.Tools.Add(new ToolDefinition { Name = "read_file", Description = "Read a file.", ParametersSchemaJson = "{\"type\":\"object\"}" });
            r.Sampling = new SamplingSettings { Temperature = 0.5, TopP = 0.9, MaxTokens = 64, Seed = 3, ReasoningEffort = "low" };
            return r;
        }

        private static async Task FormsAsync(CancellationToken ct)
        {
            using (StubModelServer server = Gateway(r => StubReply.Text("ready")))
            {
                foreach (string end in new string[] { "", "/", "/api", "/api/" })
                    using (OllamaSubject s = Subject(server.BaseUrl + _Prefix + end))
                    {
                        TestAssert.Equal("ready", (await s.SendAsync(Ask(), ct).ConfigureAwait(false)).Content, "reply for '" + end + "'");
                        TestAssert.Equal(_Prefix + "/api/chat", server.Requests.Last().Path, "chat for '" + end + "'");
                        TestAssert.Equal("stub-model-a,stub-model-b", String.Join(",", await s.ListModelsAsync(ct).ConfigureAwait(false)), "models for '" + end + "'");
                        TestAssert.Equal(_Prefix + "/api/tags", server.Requests.Last().Path, "list for '" + end + "'");
                    }
                TestAssert.Equal("", String.Join(",", server.Rejected), "nothing else is asked");
                // What the gateway does with the other API, which is why this one is needed.
                using (OpenAiCompatibleSubject s = new OpenAiCompatibleSubject(new ApiSubjectOptions { Endpoint = new Uri(server.BaseUrl + _Prefix), Model = "m" }))
                    TestAssert.Equal(404, (await TestAssert.ThrowsAsync<SubjectException>(() => s.SendAsync(Ask(), ct), "the other API").ConfigureAwait(false)).StatusCode, "status");
                TestAssert.Equal(_Prefix + "/chat/completions", server.Rejected.Single(), "the refused path");
            }
            using (StubModelServer server = new StubModelServer(r => StubReply.Text("ready")) { NativePrefix = "" })
            using (OllamaSubject s = Subject(server.BaseUrl + "/api"))
                TestAssert.Equal("ready", (await s.SendAsync(Ask(), ct).ConfigureAwait(false)).Content, "a server at the root, asked for its own API");
        }

        private static Task BodyAsync(CancellationToken ct)
        {
            using (OllamaSubject s = Subject("http://h" + _Prefix))
            {
                const string head = "{\"model\":\"m\",\"messages\":[{\"role\":\"system\",\"content\":\"Be brief.\"},{\"role\":\"user\",\"content\":\"Read.\"},{\"role\":\"assistant\",\"content\":\"\","
                    + "\"tool_calls\":[{\"type\":\"function\",\"function\":{\"index\":0,\"name\":\"read_file\",\"arguments\":{\"path\":\"a\"}}}]},"
                    + "{\"role\":\"tool\",\"content\":\"text\",\"tool_name\":\"read_file\"}],";
                const string tools = "\"tools\":[{\"type\":\"function\",\"function\":{\"name\":\"read_file\",\"description\":\"Read a file.\",\"parameters\":{\"type\":\"object\"}}}],";
                const string options = "\"options\":{\"temperature\":0.5,\"top_p\":0.9,\"num_predict\":64,\"seed\":3},\"think\":\"low\",";
                TestAssert.Equal(head + tools + options + "\"stream\":true}", s.BuildBody(Loop(), true), "everything; the reasoning of the other API is left out");
                TestAssert.Equal(s.BuildBody(Loop(), false), s.BuildBody(Loop()), "not streamed by default");
                TestAssert.Equal("{\"model\":\"m\",\"messages\":[{\"role\":\"user\",\"content\":\"Hi\"}],\"stream\":false}", s.BuildBody(Ask()), "stream is said, because the server streams by default, and nothing else that was not given");
                SubjectRequest unnamed = Loop();
                unnamed.Messages[2].Name = null;
                TestAssert.Contains(s.BuildBody(unnamed), "\"tool_name\":\"read_file\"", "a result without a name gets that of its call");
                TestAssert.Throws<ArgumentNullException>(() => s.BuildBody(null!), "no request");
            }
            using (OllamaSubject s = new OllamaSubject(new ApiSubjectOptions { Endpoint = new Uri("http://h" + _Prefix), Model = "m", EnableTools = false }))
                TestAssert.NotContains(s.BuildBody(Loop()), "\"tools\"", "tools off");
            return Task.CompletedTask;
        }

        private static Task ThinkAsync(CancellationToken ct)
        {
            Dictionary<string, string?> expected = new Dictionary<string, string?>
            {
                { "none", "false" }, { "minimal", "\"low\"" }, { "low", "\"low\"" }, { "High", "\"High\"" }, { "xhigh", "\"max\"" }, { "max", "\"max\"" }, { "", null }, { " ", null }
            };
            using (OllamaSubject s = Subject("http://h" + _Prefix))
                foreach (KeyValuePair<string, string?> item in expected)
                {
                    SubjectRequest r = Ask();
                    r.Sampling = new SamplingSettings { ReasoningEffort = item.Key };
                    TestAssert.Equal(item.Value, JsonNode.Parse(s.BuildBody(r))!["think"]?.ToJsonString(), "'" + item.Key + "'");
                }
            return Task.CompletedTask;
        }

        private static async Task ChatAsync(CancellationToken ct)
        {
            StubReply reply = new StubReply
            {
                Content = "Gr\u00fc\u00dfe \ud83d\ude00\ud83d\ude00, done.", Thinking = "First A, then B.", ServedModel = "m:8b", Usage = new TokenUsage { InputTokens = 123, OutputTokens = 45 },
                ToolCalls = new List<ToolCall> { new ToolCall { Name = "read_file", ArgumentsJson = "{\"path\":\"a\"}" }, new ToolCall { Name = "read_file", ArgumentsJson = "{\"path\":\"b\"}" } }
            };
            using (StubModelServer server = Gateway(r => reply))
            using (OllamaSubject s = Subject(server.BaseUrl + _Prefix))
                foreach (StreamingModeEnum mode in new StreamingModeEnum[] { StreamingModeEnum.Off, StreamingModeEnum.On, StreamingModeEnum.Auto })
                {
                    SubjectResponse got = await s.SendAsync(Ask(mode), ct).ConfigureAwait(false);
                    TestAssert.Equal(reply.Content, got.Content, mode + " content");
                    TestAssert.Equal(reply.Thinking, got.Reasoning, mode + " thinking");
                    TestAssert.Equal("m:8b", got.ServedModel, mode + " model");
                    TestAssert.Equal("tool_calls", got.FinishReason, mode + " finish reason");
                    TestAssert.Equal("call_0 read_file {\"path\":\"a\"}|call_1 read_file {\"path\":\"b\"}", String.Join("|", got.ToolCalls.Select(c => c.Id + " " + c.Name + " " + c.ArgumentsJson)), mode + " calls");
                    TestAssert.True(got.MalformedToolCalls == 0 && got.Usage!.InputTokens == 123 && got.Usage.OutputTokens == 45 && got.Usage.CachedInputTokens == null, mode + " usage");
                    TestAssert.Equal(mode != StreamingModeEnum.Off, got.Exchange!.Streamed, mode + " streamed");
                    TestAssert.Equal(mode == StreamingModeEnum.Off ? 0 : 5, got.Exchange.OutputParts, mode + " parts");
                    TestAssert.Contains(got.Exchange.RequestBody, "\"Hi\"", mode + " captured request");
                    TestAssert.Contains(got.Exchange.ResponseBody, "prompt_eval_count", mode + " captured response");
                    TestAssert.Equal("Bearer " + _Key, server.Requests.Last().Headers["authorization"], mode + " key");
                }
            using (ScriptedHandler h = Scripted("application/json", "{\"message\":{\"content\":\"x\"},\"done\":true,\"done_reason\":\"stop\",\"prompt_eval_count\":9,\"prompt_eval_cached_count\":4,\"eval_count\":1}"))
            using (OllamaSubject s = Subject("http://h" + _Prefix, h))
                TestAssert.Equal((long?)4, (await s.SendAsync(Ask(), ct).ConfigureAwait(false)).Usage!.CachedInputTokens, "cached tokens");
            using (ScriptedHandler h = Scripted("application/json", "{\"message\":{\"content\":\"x\"},\"done\":true}"))
            using (OllamaSubject s = Subject("http://h" + _Prefix, h))
            {
                SubjectResponse bare = await s.SendAsync(Ask(), ct).ConfigureAwait(false);
                TestAssert.True(bare.Usage == null && bare.FinishReason == null && bare.Reasoning == null, "what the server leaves out stays unknown");
            }
        }

        private static async Task ToolLoopAsync(CancellationToken ct)
        {
            foreach (StreamingModeEnum mode in new StreamingModeEnum[] { StreamingModeEnum.Off, StreamingModeEnum.On })
            {
                int n = 0;
                using (StubModelServer server = Gateway(r => ++n > 2 ? StubReply.Text("Done.") : new StubReply
                {
                    Thinking = "Plan " + n + ".",
                    ToolCalls = n == 1
                        ? new List<ToolCall> { new ToolCall { Name = "read_file", ArgumentsJson = "{\"path\":\"a\"}" }, new ToolCall { Name = "list_files", ArgumentsJson = "{}" } }
                        : new List<ToolCall> { new ToolCall { Name = "read_file", ArgumentsJson = "{\"path\":\"b\"}" } }
                }))
                using (OllamaSubject s = Subject(server.BaseUrl + _Prefix))
                {
                    CaseInstance testCase = new CaseInstance();
                    SessionScript session = new SessionScript { Tools = new ToolEnvironment { Tools = new List<string> { "read_file", "list_files" }, Files = new Dictionary<string, string> { { "a", "text of a" }, { "b", "text of b" } } } };
                    session.Turns.Add(new TurnScript { User = "Read both." });
                    session.Turns.Add(new TurnScript { User = "Thanks." });
                    testCase.Sessions = new List<SessionScript> { session };
                    RequestGateway gateway = new RequestGateway(s, new RateLimiter(null), new RunBudget(null, null, null), 0, 0);
                    TrialOutcome outcome = await TrialRunner.RunAsync(testCase, gateway, new TrialRunSettings { MaxToolIterations = 5, Policy = new RequestPolicy { Streaming = mode } }, ct).ConfigureAwait(false);
                    TestAssert.True(outcome.Error == null, mode + " error: " + outcome.Error);
                    TestAssert.Equal(4, server.Requests.Count, mode + " requests");
                    JsonArray sent = (JsonArray)JsonNode.Parse(server.Requests.Last().RawBody)!["messages"]!;
                    TestAssert.Equal("user,assistant,tool,tool,assistant,tool,assistant,user", String.Join(",", sent.Select(m => (string?)m!["role"])), mode + " roles");
                    TestAssert.Equal("Plan 1.|Plan 2.|", (string?)sent[1]!["thinking"] + "|" + (string?)sent[4]!["thinking"] + "|" + (string?)sent[6]!["thinking"], mode + " thinking goes back with calls");
                    TestAssert.Equal("read_file,list_files,read_file", String.Join(",", new int[] { 2, 3, 5 }.Select(i => (string?)sent[i]!["tool_name"])), mode + " names of results");
                    TestAssert.Equal("text of a|text of b", (string?)sent[2]!["content"] + "|" + (string?)sent[5]!["content"], mode + " results");
                    TestAssert.Equal("b", (string?)sent[4]!["tool_calls"]![0]!["function"]!["arguments"]!["path"], mode + " arguments are an object");
                    TestAssert.NotContains(server.Requests.Last().RawBody, "call_", mode + " ids that Waffle made up are not sent");
                }
            }
        }

        private static async Task ServerIdsAsync(CancellationToken ct)
        {
            using (ScriptedHandler h = Scripted("application/json", "{\"message\":{\"content\":\"\",\"tool_calls\":[{\"id\":\"call_x7f3\",\"function\":{\"index\":0,\"name\":\"read_file\",\"arguments\":{\"path\":\"a\"}}},{\"function\":{\"name\":\"\",\"arguments\":null}}]},\"done\":true}"))
            using (OllamaSubject s = Subject("http://h" + _Prefix, h))
            {
                SubjectRequest r = Ask();
                SubjectResponse got = await s.SendAsync(r, ct).ConfigureAwait(false);
                TestAssert.Equal(1, got.MalformedToolCalls, "a call without a name is malformed");
                r.Messages.Add(new ChatMessage { Role = MessageRoleEnum.Assistant, ToolCalls = new List<ToolCall> { got.ToolCalls[0], new ToolCall { Id = "call_1", Name = "other", ArgumentsJson = "{broken" } } });
                r.Messages.Add(new ChatMessage { Role = MessageRoleEnum.Tool, Content = "text", ToolCallId = "call_x7f3" });
                JsonNode sent = JsonNode.Parse(s.BuildBody(r))!["messages"]!;
                TestAssert.Equal("call_x7f3", (string?)sent[1]!["tool_calls"]![0]!["id"], "id of the call");
                TestAssert.Equal("call_x7f3 read_file", (string?)sent[2]!["tool_call_id"] + " " + (string?)sent[2]!["tool_name"], "id and name of the result");
                TestAssert.Equal("{}", sent[1]!["tool_calls"]![1]!["function"]!["arguments"]!.ToJsonString(), "broken arguments");
            }
        }

        private static async Task FinishReasonsAsync(CancellationToken ct)
        {
            const string call = ",\"tool_calls\":[{\"function\":{\"name\":\"f\",\"arguments\":{}}}]";
            foreach (string[] item in new string[][] { new string[] { "stop", "", "stop" }, new string[] { "length", "", "length" }, new string[] { "stop", call, "tool_calls" }, new string[] { "length", call, "length" }, new string[] { "load", "", "load" } })
            {
                string body = "{\"message\":{\"content\":\"x\"" + item[1] + "},\"done\":true,\"done_reason\":\"" + item[0] + "\"}";
                foreach (StreamingModeEnum mode in new StreamingModeEnum[] { StreamingModeEnum.Off, StreamingModeEnum.On })
                    using (ScriptedHandler h = Scripted(mode == StreamingModeEnum.On ? "application/x-ndjson" : "application/json", body))
                    using (OllamaSubject s = Subject("http://h" + _Prefix, h))
                        TestAssert.Equal(item[2], (await s.SendAsync(Ask(mode), ct).ConfigureAwait(false)).FinishReason, mode + " " + body);
            }
        }

        private static async Task TimingsAsync(CancellationToken ct)
        {
            using (ScriptedHandler h = Scripted("application/x-ndjson", Piece("\"content\":\"\""), Piece("\"content\":\"\",\"thinking\":\"Hm\""), Piece("\"content\":\"a\""), Piece("\"content\":\"b\""), Piece("\"content\":\"\",\"tool_calls\":[{\"function\":{\"name\":\"f\",\"arguments\":{}}}]"), _Done))
            using (OllamaSubject s = Subject("http://h" + _Prefix, h))
            {
                SubjectExchange e = (await s.SendAsync(Ask(StreamingModeEnum.On), ct).ConfigureAwait(false)).Exchange!;
                TestAssert.True(e.Streamed && e.OutputParts == 4, "parts: " + e.OutputParts);
                TestAssert.True(e.FirstReasoningMs < e.FirstTextMs && e.FirstTextMs < e.FirstToolCallMs && e.FirstOutputMs == e.FirstReasoningMs && e.LastOutputMs == e.FirstToolCallMs, "order: " + e.FirstReasoningMs + " " + e.FirstTextMs + " " + e.FirstToolCallMs);
                TestAssert.True(e.GapMedianMs > 0 && e.TotalMs >= e.LastOutputMs, "gaps");
            }
        }

        private static async Task ContentTypesAsync(CancellationToken ct)
        {
            const string whole = "{\n  \"model\": \"m\",\n  \"message\": {\n    \"content\": \"ab\"\n  },\n  \"done\": true,\n  \"done_reason\": \"stop\"\n}\n";
            string[] pieces = new string[] { Piece("\"content\":\"a\""), "\r\n", Piece("\"content\":\"b\""), _Done };
            foreach (string type in new string[] { "application/x-ndjson", "application/json", "application/json; charset=utf-8", "text/plain" })
                using (ScriptedHandler h = Scripted(type, pieces))
                using (OllamaSubject s = Subject("http://h" + _Prefix, h))
                {
                    SubjectResponse got = await s.SendAsync(Ask(StreamingModeEnum.On), ct).ConfigureAwait(false);
                    TestAssert.True(got.Content == "ab" && got.Exchange!.Streamed && got.Exchange.OutputParts == 2, type + ": " + got.Content);
                }
            foreach (string one in new string[] { whole, whole.Replace("\n", "", StringComparison.Ordinal) })
                using (ScriptedHandler h = Scripted("application/json", one.Substring(0, 30), one.Substring(30)))
                using (OllamaSubject s = Subject("http://h" + _Prefix, h))
                {
                    SubjectResponse got = await s.SendAsync(Ask(StreamingModeEnum.On), ct).ConfigureAwait(false);
                    TestAssert.True(got.Content == "ab" && !got.Exchange!.Streamed && got.Exchange.OutputParts == 0 && got.Exchange.FirstOutputMs == null, "one document: " + one);
                }
        }

        private static async Task ErrorsBeforeAsync(CancellationToken ct)
        {
            StubReply reply = new StubReply();
            using (StubModelServer server = Gateway(r => reply))
            using (OllamaSubject s = Subject(server.BaseUrl + _Prefix))
                foreach (StreamingModeEnum mode in new StreamingModeEnum[] { StreamingModeEnum.Off, StreamingModeEnum.On })
                {
                    foreach (int status in new int[] { 400, 401, 404, 429, 500, 503 })
                    {
                        reply = new StubReply { StatusCode = status, RawBody = "{\"error\":\"refused " + _Key + "\"}", RetryAfterSeconds = 7 };
                        SubjectException ex = await TestAssert.ThrowsAsync<SubjectException>(() => s.SendAsync(Ask(mode), ct), "status " + status).ConfigureAwait(false);
                        TestAssert.True(ex.StatusCode == status && ex.IsTransient == (status == 429 || status >= 500) && ex.RetryAfter == TimeSpan.FromSeconds(7), mode + " " + status + ": " + ex.IsTransient);
                        TestAssert.NotContains(ex.Message + ex.Exchange!.ResponseBody, _Key, "the key");
                        TestAssert.Contains(ex.Message, "refused ***", "the reason");
                    }
                    reply = new StubReply { StatusCode = 400, RawBody = "{\"error\":\"registry.ollama.ai/library/m does not support tools\"}" };
                    await TestAssert.ThrowsAsync<ToolsUnsupportedException>(() => s.SendAsync(Ask(mode), ct), "no tools").ConfigureAwait(false);
                    reply = new StubReply { StatusCode = 500, RawBody = "{\"error\":\"prediction aborted, token repeat limit reached\"}" };
                    TestAssert.Equal("repetition", (await s.SendAsync(Ask(mode), ct).ConfigureAwait(false)).FinishReason, mode + " repetition");
                    reply = new StubReply { StatusCode = 500, RawBody = "{\"error\":\"error parsing tool call: raw='{', err=unexpected end of JSON input\"}" };
                    SubjectResponse unread = await s.SendAsync(Ask(mode), ct).ConfigureAwait(false);
                    TestAssert.True(unread.FinishReason == "malformed_tool_call" && unread.MalformedToolCalls == 1, mode + " unreadable call");
                    reply = new StubReply { RawBody = "{\"error\":\"no upstream for " + _Key + "\"}" };
                    SubjectException hidden = await TestAssert.ThrowsAsync<SubjectException>(() => s.SendAsync(Ask(mode), ct), "an error with status 200").ConfigureAwait(false);
                    TestAssert.Contains(hidden.Message, "no upstream for ***", mode + " an error with status 200");
                }
        }

        private static async Task ErrorsInsideAsync(CancellationToken ct)
        {
            SubjectException ex = await FailAsync("application/x-ndjson", new string[] { Piece("\"content\":\"a\""), "{\"error\":\"an error was encountered while running the model: " + _Key + "\"}\n" }, ct).ConfigureAwait(false);
            TestAssert.True(ex.Failure == SubjectFailureEnum.StreamError && ex.IsTransient && ex.Exchange!.OutputParts == 1, "error in the stream: " + ex.Failure);
            TestAssert.NotContains(ex.Message, _Key, "the key");
            foreach (string[] item in new string[][] { new string[] { "prediction aborted, token repeat limit reached", "repetition" }, new string[] { "error parsing tool call: raw='{'", "malformed_tool_call" } })
                using (ScriptedHandler h = Scripted("application/x-ndjson", Piece("\"content\":\"a\""), "{\"error\":\"" + item[0] + "\"}\n"))
                using (OllamaSubject s = Subject("http://h" + _Prefix, h))
                    TestAssert.Equal(item[1], (await s.SendAsync(Ask(StreamingModeEnum.On), ct).ConfigureAwait(false)).FinishReason, item[0]);
        }

        private static async Task CutAsync(CancellationToken ct)
        {
            string a = Piece("\"content\":\"a\"");
            foreach (string type in new string[] { "application/x-ndjson", "application/json" })
            {
                foreach (string[] pieces in new string[][] { new string[] { a }, new string[] { a, a }, new string[] { a, a.Substring(0, 40) }, new string[] { a.Substring(0, 40) }, new string[] { "" } })
                {
                    SubjectException ex = await FailAsync(type, pieces, ct).ConfigureAwait(false);
                    TestAssert.True(ex.Failure == SubjectFailureEnum.StreamIncomplete && ex.IsTransient, type + " cut: " + String.Join("", pieces) + ": " + ex.Failure);
                }
                foreach (string[] pieces in new string[][] { new string[] { "<html>busy</html>" }, new string[] { a, "{broken\n", a }, new string[] { a, "busy" }, new string[] { "[1]\n" }, new string[] { "{broken\n", a } })
                {
                    SubjectException ex = await FailAsync(type, pieces, ct).ConfigureAwait(false);
                    TestAssert.True(ex.Failure == SubjectFailureEnum.MalformedResponse && !ex.IsTransient, type + " nonsense: " + String.Join("", pieces) + ": " + ex.Failure);
                }
            }
        }

        private static async Task RetriesAsync(CancellationToken ct)
        {
            using (ScriptedHandler h = new ScriptedHandler(n => n == 0
                ? ScriptedHandler.Reply(503, "application/json", new List<ScriptedChunk> { ScriptedChunk.Text("{\"error\":\"server busy\"}") })
                : ScriptedHandler.Reply(200, "application/x-ndjson", new List<ScriptedChunk> { ScriptedChunk.Text(Piece("\"content\":\"a\"") + (n == 1 ? "" : _Done)) })))
            using (OllamaSubject s = Subject("http://h" + _Prefix, h))
            {
                CaseInstance testCase = new CaseInstance();
                SessionScript session = new SessionScript();
                session.Turns.Add(new TurnScript { User = "Hi" });
                testCase.Sessions = new List<SessionScript> { session };
                RequestGateway gateway = new RequestGateway(s, new RateLimiter(null), new RunBudget(null, null, null), 3, 0);
                TrialOutcome outcome = await TrialRunner.RunAsync(testCase, gateway, new TrialRunSettings { Policy = new RequestPolicy { Streaming = StreamingModeEnum.On } }, ct).ConfigureAwait(false);
                TestAssert.True(outcome.Error == null, "error: " + outcome.Error);
                TestAssert.Equal(3, h.Bodies.Count, "attempts");
                TestAssert.Equal("a", outcome.Transcript.Sessions[0].Messages.Last().Content, "the pieces of the cut attempt are dropped");
            }
        }

        private static async Task StreamRefusedAsync(CancellationToken ct)
        {
            using (StubModelServer server = Gateway(r => r.RawBody.Contains("\"stream\":true", StringComparison.Ordinal) ? new StubReply { StatusCode = 400, RawBody = "{\"error\":\"streaming is not allowed\"}" } : StubReply.Text("ready")))
            using (OllamaSubject s = Subject(server.BaseUrl + _Prefix))
            {
                SubjectResponse got = await s.SendAsync(Ask(StreamingModeEnum.Auto), ct).ConfigureAwait(false);
                TestAssert.True(got.Content == "ready" && got.Exchange!.StreamRefused && !got.Exchange.Streamed, "asked again");
                await s.SendAsync(Ask(StreamingModeEnum.Auto), ct).ConfigureAwait(false);
                TestAssert.Equal(3, server.Requests.Count, "not asked a second time");
            }
        }

        private static async Task LookupsAsync(CancellationToken ct)
        {
            bool loaded = false;
            string weights = new string('a', 64);
            using (StubModelServer server = Gateway(r =>
            {
                loaded |= r.Messages.Count < 1;
                return new StubReply { RawBody = "{\"model\":\"m\",\"message\":{\"role\":\"assistant\",\"content\":\"\"},\"done_reason\":\"load\",\"done\":true}" };
            }))
            using (OllamaSubject s = Subject(server.BaseUrl + _Prefix + "/"))
            {
                server.Models = new List<string> { "zeta", "alpha:7b", "team/alpha" };
                server.OtherRoutes = path => path == _Prefix + "/api/show"
                    ? new StubReply { RawBody = "{\"modelfile\":\"FROM /x/sha256-" + weights + "\",\"parameters\":\"num_ctx 8192\",\"details\":{\"parameter_size\":\"8.2B\",\"quantization_level\":\"Q8_0\"},\"model_info\":{\"x.context_length\":40960}}" }
                    : path == _Prefix + "/api/ps" ? new StubReply { RawBody = loaded ? "{\"models\":[{\"name\":\"m:latest\",\"context_length\":4096}]}" : "{\"models\":[]}" } : null;
                SubjectSpec spec = new SubjectSpec { Provider = "ollama", Endpoint = server.BaseUrl + _Prefix + "/", ApiKeyEnv = "K" };
                TestAssert.Equal("alpha:7b,team/alpha,zeta", String.Join(",", await ModelDiscovery.ListAsync(spec, n => n == "K" ? _Key : null, ct).ConfigureAwait(false)), "models");
                ModelDescription? told = await s.DescribeModelAsync(ct).ConfigureAwait(false);
                TestAssert.Equal("Q8_0 8.2B 8192 " + weights, told!.Quantization + " " + told.ParameterSize + " " + told.ContextTokens + " " + told.WeightsDigest, "description");
                TestAssert.Equal((int?)40960, await s.DetectContextWindowAsync(ct).ConfigureAwait(false), "largest window");
                TestAssert.Equal(8192, (await s.DiscoverContextWindowAsync(ct).ConfigureAwait(false)).Effective()!.Tokens, "window before the model is loaded");
                TestAssert.True(!loaded, "a question does not load the model");
                TestAssert.Equal(4096, (await s.LoadContextWindowAsync(ct).ConfigureAwait(false)).Effective()!.Tokens, "window of the loaded model");
                TestAssert.True(loaded && server.Requests.All(r => r.Headers.TryGetValue("authorization", out string? key) && key == "Bearer " + _Key), "every call has the key");
                TestAssert.Equal("", String.Join(",", server.Rejected), "nothing outside the path is asked");
            }
        }

        private static async Task OnlyChatAndTagsAsync(CancellationToken ct)
        {
            using (StubModelServer server = Gateway(null))
            {
                server.Models = new List<string> { "other", "m:latest" };
                using (OllamaSubject s = Subject(server.BaseUrl + _Prefix))
                {
                    ModelDescription? told = await s.DescribeModelAsync(ct).ConfigureAwait(false);
                    TestAssert.True(told!.Quantization == "Q4_K_M" && told.ParameterSize == "8.0B" && told.ContextTokens == null, "description from the list");
                    ContextWindowReport window = await s.LoadContextWindowAsync(ct).ConfigureAwait(false);
                    TestAssert.True(window.Findings.Count == 0 && window.Reason != null, "no window, with a reason");
                    TestAssert.True(await s.DetectContextWindowAsync(ct).ConfigureAwait(false) == null, "no largest window");
                }
                server.Models = new List<string> { "other" };
                using (OllamaSubject s = Subject(server.BaseUrl + _Prefix)) TestAssert.True(await s.DescribeModelAsync(ct).ConfigureAwait(false) == null, "details of another model are not used");
                TestAssert.Equal("", String.Join(",", server.Rejected), "nothing outside the path is asked");
            }
        }

        private static async Task PerfectAsync(CancellationToken ct)
        {
            WaffleEvaluator evaluator = new WaffleEvaluator();
            foreach (StreamingModeEnum mode in new StreamingModeEnum[] { StreamingModeEnum.Off, StreamingModeEnum.On })
            {
                EvaluationRequest request = FlawRunner.Request(new List<string> { "tools", "output", "consistency" }, 1, 1);
                request.Streaming = mode;
                EvaluationPlan plan = await evaluator.PlanAsync(request, ct).ConfigureAwait(false);
                using (BehaviorSubject oracle = new BehaviorSubject(new BehaviorModel(), plan.Cases.Select(c => c.Case)))
                using (StubModelServer server = Gateway(r =>
                {
                    SubjectRequest asked = new SubjectRequest { System = r.System, Messages = r.Messages, Tools = r.Tools };
                    SubjectResponse said = oracle.Model.Respond(asked, oracle.Find(asked));
                    return new StubReply { Content = said.Content, ToolCalls = said.ToolCalls, Thinking = "Hm." };
                }))
                using (OllamaSubject s = Subject(server.BaseUrl + _Prefix))
                {
                    request.Subject = s;
                    request.SecretValues.Add(_Key);
                    EvaluationReport report = await evaluator.RunAsync(request, null, ct).ConfigureAwait(false);
                    TestAssert.Equal(3, report.Dimensions.Count(d => d.Score != null), mode + " dimensions");
                    foreach (DimensionResult d in report.Dimensions) TestAssert.True(d.Score == 1.0, mode + " " + d.Id + " scored " + d.Score + ": " + String.Join(", ", report.Cases.Where(c => c.Dimension == d.Id && c.Score != 1.0).Select(c => c.CaseId)));
                    TestAssert.Equal("ollama " + server.BaseUrl + _Prefix + "/api", report.Subject.Provider + " " + report.Subject.Endpoint, "the report says which API was used");
                    TestAssert.NotContains(JsonReportWriter.Serialize(report), _Key, "the key in the report");
                    TestAssert.Equal("", String.Join(",", server.Rejected), mode + " nothing outside the path is asked");
                }
            }
        }

        private static async Task PerformanceAsync(CancellationToken ct)
        {
            using (StubModelServer server = Gateway(r => new StubReply { Content = "one two three", DelayMs = 5 }))
            using (OllamaSubject s = Subject(server.BaseUrl + _Prefix))
            {
                PerformanceRequest request = new PerformanceRequest { Subject = s, Seed = 7, Probes = new List<string> { PerformanceProbes.Latency }, Settings = new RunSettings { WarmupIterations = 0, Repetitions = 2 } };
                PerformanceResult result = await new PerformanceEvaluator().RunAsync(request, null, ct).ConfigureAwait(false);
                TestAssert.True(result.Samples.Count > 0 && result.Samples.All(x => x.Error == null && x.Exchange!.Streamed && x.Exchange.FirstOutputMs > 0), "samples: " + String.Join("; ", result.Samples.Select(x => x.Error)));
                TestAssert.Equal("", String.Join(",", server.Rejected), "nothing outside the path is asked");
            }
        }

        private static async Task RunnerListsAsync(CancellationToken ct)
        {
            using (StubModelServer server = Gateway(null))
            {
                List<string> ids = await new EvaluatorRunnerExecutor().ListModelsAsync(new SubjectSpec { Provider = "ollama", Endpoint = server.BaseUrl + _Prefix + "/", Model = "m", ApiKeyEnv = "K" }, n => n == "K" ? _Key : null, new RunnerSecrets(), ct).ConfigureAwait(false);
                TestAssert.Equal("stub-model-a,stub-model-b", String.Join(",", ids), "models");
                TestAssert.Equal("Bearer " + _Key, server.Requests.Single().Headers["authorization"], "key");
            }
        }

        private static async Task RunnerRunsAsync(CancellationToken ct)
        {
            using (StubModelServer server = Gateway(r => StubReply.Text("4")))
            using (RunnerFixture f = new RunnerFixture { Executor = null })
            {
                await f.StartAsync().ConfigureAwait(false);
                RunnerRunOffer offer = RunnerFixture.Offer("r1");
                offer.Subject.Provider = "ollama";
                offer.Subject.Endpoint = server.BaseUrl + _Prefix + "/";
                offer.Subject.Model = "stub-model-a";
                offer.Settings = new RunnerRunSettings { Dimensions = new List<string> { "output" }, Variants = 1, Trials = 1, Seed = 11, MaxRetries = 0 };
                await f.SendAsync(offer).ConfigureAwait(false);
                RunnerRunCompleted end = await f.EndAsync("r1").ConfigureAwait(false);
                TestAssert.Equal("Completed", end.Outcome.ToString(), "end: " + end.Reason);
                TestAssert.True(server.Requests.Any(r => r.Path == _Prefix + "/api/chat") && server.Rejected.Count == 0, "requests");
                f.NoViolations();
            }
        }
    }
}
