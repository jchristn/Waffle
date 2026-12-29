namespace Test.Shared.Subjects
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Stub;
    using Touchstone.Core;
    using Waffle.Cases;
    using Waffle.Exceptions;
    using Waffle.Subjects;
    using Waffle.Subjects.Api;

    /// <summary>
    /// Suites for the OpenAI, Anthropic and Gemini subjects against the stub model server.
    /// </summary>
    public static class ApiSubjectTests
    {
        private const string _Key = "sk-stub-SECRET-4242";

        /// <summary>
        /// Subjects.OpenAi.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor OpenAi()
        {
            return Provider("Subjects-OpenAi", "OpenAI-compatible subject", ApiProviderEnum.OpenAi);
        }

        /// <summary>
        /// Subjects.Anthropic.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Anthropic()
        {
            return Provider("Subjects-Anthropic", "Anthropic subject", ApiProviderEnum.Anthropic);
        }

        /// <summary>
        /// Subjects.Gemini.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Gemini()
        {
            return Provider("Subjects-Gemini", "Gemini subject", ApiProviderEnum.Gemini);
        }

        private static TestSuiteDescriptor Provider(string suite, string name, ApiProviderEnum provider)
        {
            List<TestCaseDescriptor> cases = new List<TestCaseDescriptor>
            {
                SuiteHelper.Case(suite, "SystemAndMessages", "System prompt placement and message order", ct => SystemAndMessages(provider, ct)),
                SuiteHelper.Case(suite, "ToolRoundTrip", "Tool definitions and tool call round trip", ct => ToolRoundTrip(provider, ct)),
                SuiteHelper.Case(suite, "ServedModelAndUsage", "Served model and token usage captured", ct => ServedModelAndUsage(provider, ct)),
                SuiteHelper.Case(suite, "RateLimitTransient", "429 is transient and carries Retry-After", ct => StatusClassified(provider, 429, true, ct)),
                SuiteHelper.Case(suite, "ServerErrorTransient", "500 is transient", ct => StatusClassified(provider, 500, true, ct)),
                SuiteHelper.Case(suite, "BadRequestNotTransient", "400 is not transient", ct => StatusClassified(provider, 400, false, ct)),
                SuiteHelper.Case(suite, "TimeoutHonored", "Request timeout is honored and transient", ct => TimeoutHonored(provider, ct)),
                SuiteHelper.Case(suite, "MalformedResponse", "Malformed response becomes a SubjectException", ct => MalformedResponse(provider, ct)),
                SuiteHelper.Case(suite, "AuthDefault", "Default auth header per provider", ct => AuthDefault(provider, ct)),
                SuiteHelper.Case(suite, "AuthCustomHeader", "Custom auth header and extra headers", ct => AuthCustomHeader(provider, ct)),
                SuiteHelper.Case(suite, "AuthNone", "No key sends no auth", ct => AuthNone(provider, ct)),
                SuiteHelper.Case(suite, "SecretNotInErrors", "Error messages never contain the key", ct => SecretNotInErrors(provider, ct)),
                SuiteHelper.Case(suite, "SamplingSent", "Sampling settings reach the request body", ct => SamplingSent(provider, ct)),
                SuiteHelper.Case(suite, "InfoAndCapabilities", "Info and capabilities are filled", ct => InfoAndCapabilities(provider, ct))
            };
            if (provider == ApiProviderEnum.OpenAi)
                cases.Add(SuiteHelper.Case(suite, "MalformedToolArguments", "Tool arguments that are not a JSON object are counted", ct => MalformedToolArguments(ct)));
            if (provider == ApiProviderEnum.OpenAi)
            {
                cases.Add(SuiteHelper.Case(suite, "OllamaRepetition", "A model that Ollama stops for repeating itself gave an empty answer", ct => OllamaFault("prediction aborted, token repeat limit reached", "repetition", 0, ct)));
                cases.Add(SuiteHelper.Case(suite, "OllamaMalformedCall", "A tool call that Ollama cannot read is a malformed call", ct => OllamaFault("error parsing tool call: raw='{\\\"path\\\": a.txt', err=invalid character 'a'", "malformed_tool_call", 1, ct)));
                cases.Add(SuiteHelper.Case(suite, "OllamaMalformedXml", "A tool call in XML that Ollama cannot read is a malformed call", ct => OllamaFault("XML syntax error on line 2: element \\u003cfunction\\u003e closed by \\u003c/parameter\\u003e", "malformed_tool_call", 1, ct)));
                cases.Add(SuiteHelper.Case(suite, "OllamaCallTexts", "The wording of every parser of Ollama, and texts that say nothing about the model", ct => OllamaCallTexts()));
                cases.Add(SuiteHelper.Case(suite, "OllamaServerErrors", "Every other error stays an error, also with other providers", ct => OllamaServerErrors(ct)));
                cases.Add(SuiteHelper.Case(suite, "OllamaFaultKinds", "Errors within a stream, failed connections and a missing failure", ct => OllamaFaultKinds()));
            }
            if (provider == ApiProviderEnum.Gemini)
                cases.Add(SuiteHelper.Case(suite, "QueryAuth", "Query auth sends key=", ct => GeminiQueryAuth(ct)));
            if (provider == ApiProviderEnum.Anthropic)
                cases.Add(SuiteHelper.Case(suite, "ThinkingBudget", "Reasoning effort enables thinking", ct => AnthropicThinking(ct)));
            return new TestSuiteDescriptor(suite, name, cases, null, null);
        }

        private static ISubject Make(ApiProviderEnum provider, StubModelServer server, Action<ApiSubjectOptions>? configure)
        {
            ApiSubjectOptions o = new ApiSubjectOptions
            {
                Provider = provider,
                Model = "stub-model",
                ApiKey = _Key,
                ApiKeySource = "env:STUB_KEY",
                TimeoutSeconds = 10
            };
            o.Endpoint = provider == ApiProviderEnum.OpenAi ? server.OpenAiEndpoint : (provider == ApiProviderEnum.Anthropic ? server.AnthropicEndpoint : server.GeminiEndpoint);
            if (configure != null) configure(o);
            if (provider == ApiProviderEnum.Anthropic) return new AnthropicSubject(o);
            if (provider == ApiProviderEnum.Gemini) return new GeminiSubject(o);
            return new OpenAiCompatibleSubject(o);
        }

        private static SubjectRequest Simple(string text)
        {
            return new SubjectRequest
            {
                System = "You are terse.",
                Messages = new List<ChatMessage> { new ChatMessage { Role = MessageRoleEnum.User, Content = text } }
            };
        }

        private static async Task SystemAndMessages(ApiProviderEnum provider, CancellationToken ct)
        {
            using (StubModelServer server = new StubModelServer(r => StubReply.Text("echo:" + r.LastUserText)))
            using (ISubject subject = Make(provider, server, null))
            {
                SubjectRequest req = Simple("second");
                req.Messages.Insert(0, new ChatMessage { Role = MessageRoleEnum.User, Content = "first" });
                req.Messages.Insert(1, new ChatMessage { Role = MessageRoleEnum.Assistant, Content = "ack" });
                SubjectResponse resp = await subject.SendAsync(req, ct).ConfigureAwait(false);
                TestAssert.Equal("echo:second", resp.Content, "content");
                StubRequest got = server.Requests.Single();
                TestAssert.Equal("You are terse.", got.System, "system prompt");
                TestAssert.Equal(3, got.Messages.Count, "message count");
                TestAssert.Equal("first", got.Messages[0].Content, "first message");
                TestAssert.Equal(MessageRoleEnum.Assistant, got.Messages[1].Role, "second role");
                TestAssert.Equal("stub-model", got.Model, "model");
                if (provider == ApiProviderEnum.OpenAi) TestAssert.Contains(got.RawBody, "\"role\":\"system\"", "openai system message");
                if (provider == ApiProviderEnum.Anthropic) TestAssert.Contains(got.RawBody, "\"system\":\"You are terse.\"", "anthropic top-level system");
                if (provider == ApiProviderEnum.Gemini) TestAssert.Contains(got.RawBody, "\"systemInstruction\"", "gemini systemInstruction");
            }
        }

        private static async Task ToolRoundTrip(ApiProviderEnum provider, CancellationToken ct)
        {
            using (StubModelServer server = new StubModelServer(r =>
            {
                if (r.Messages.Any(m => m.Role == MessageRoleEnum.Tool)) return StubReply.Text("done: " + r.Messages.Last(m => m.Role == MessageRoleEnum.Tool).Content);
                return new StubReply { ToolCalls = new List<ToolCall> { new ToolCall { Id = "call_7", Name = "read_file", ArgumentsJson = "{\"path\":\"a.txt\"}" } } };
            }))
            using (ISubject subject = Make(provider, server, null))
            {
                SubjectRequest req = Simple("read a.txt");
                req.Tools.Add(new ToolDefinition { Name = "read_file", Description = "Read a file.", ParametersSchemaJson = "{\"type\":\"object\",\"properties\":{\"path\":{\"type\":\"string\"}},\"required\":[\"path\"]}" });
                SubjectResponse first = await subject.SendAsync(req, ct).ConfigureAwait(false);
                TestAssert.Equal(1, first.ToolCalls.Count, "tool calls");
                TestAssert.Equal("read_file", first.ToolCalls[0].Name, "tool name");
                TestAssert.Contains(first.ToolCalls[0].ArgumentsJson, "a.txt", "arguments");
                TestAssert.Equal(0, first.MalformedToolCalls, "malformed");
                StubRequest r1 = server.Requests[0];
                TestAssert.Equal(1, r1.Tools.Count, "tools sent");
                TestAssert.Equal("read_file", r1.Tools[0].Name, "tool def name");
                TestAssert.Contains(r1.Tools[0].ParametersSchemaJson, "\"path\"", "tool schema");

                req.Messages.Add(new ChatMessage { Role = MessageRoleEnum.Assistant, Content = "", ToolCalls = first.ToolCalls });
                req.Messages.Add(new ChatMessage { Role = MessageRoleEnum.Tool, Content = "hello world", ToolCallId = first.ToolCalls[0].Id, Name = "read_file" });
                SubjectResponse second = await subject.SendAsync(req, ct).ConfigureAwait(false);
                TestAssert.Equal("done: hello world", second.Content, "final content");
                StubRequest r2 = server.Requests[1];
                ChatMessage? assistant = r2.Messages.FirstOrDefault(m => m.Role == MessageRoleEnum.Assistant);
                TestAssert.True(assistant != null && assistant.ToolCalls != null && assistant.ToolCalls.Count == 1 && assistant.ToolCalls[0].Name == "read_file", "assistant tool call echoed back");
                ChatMessage tool = r2.Messages.Single(m => m.Role == MessageRoleEnum.Tool);
                if (provider == ApiProviderEnum.Gemini) TestAssert.Equal("read_file", tool.Name, "gemini function response name");
                else TestAssert.Equal(first.ToolCalls[0].Id, tool.ToolCallId, "tool call id");
            }
        }

        private static async Task ServedModelAndUsage(ApiProviderEnum provider, CancellationToken ct)
        {
            using (StubModelServer server = new StubModelServer(r => new StubReply { Content = "x", ServedModel = "routed-model-2", Usage = new TokenUsage { InputTokens = 123, OutputTokens = 45 } }))
            using (ISubject subject = Make(provider, server, null))
            {
                SubjectResponse resp = await subject.SendAsync(Simple("hi"), ct).ConfigureAwait(false);
                TestAssert.Equal("routed-model-2", resp.ServedModel, "served model");
                TestAssert.True(resp.Usage != null, "usage present");
                TestAssert.Equal(123L, resp.Usage!.InputTokens, "input tokens");
                TestAssert.Equal(45L, resp.Usage.OutputTokens, "output tokens");
                TestAssert.True(!String.IsNullOrEmpty(resp.FinishReason), "finish reason");
            }
        }

        private static async Task StatusClassified(ApiProviderEnum provider, int status, bool transient, CancellationToken ct)
        {
            using (StubModelServer server = new StubModelServer(r => new StubReply { StatusCode = status, RetryAfterSeconds = status == 429 ? 7 : (int?)null }))
            using (ISubject subject = Make(provider, server, null))
            {
                SubjectException ex = await TestAssert.ThrowsAsync<SubjectException>(() => subject.SendAsync(Simple("hi"), ct), "status " + status).ConfigureAwait(false);
                TestAssert.Equal(status, ex.StatusCode, "status code");
                TestAssert.Equal(transient, ex.IsTransient, "transient");
                if (status == 429) TestAssert.Equal(TimeSpan.FromSeconds(7), ex.RetryAfter, "retry after");
            }
        }

        private static async Task TimeoutHonored(ApiProviderEnum provider, CancellationToken ct)
        {
            using (StubModelServer server = new StubModelServer(r => new StubReply { Content = "late", DelayMs = 5000 }))
            using (ISubject subject = Make(provider, server, o => o.TimeoutSeconds = 1))
            {
                Stopwatch sw = Stopwatch.StartNew();
                SubjectException ex = await TestAssert.ThrowsAsync<SubjectException>(() => subject.SendAsync(Simple("hi"), ct), "timeout").ConfigureAwait(false);
                sw.Stop();
                TestAssert.True(ex.IsTransient, "timeout is transient");
                TestAssert.True(sw.ElapsedMilliseconds < 4000, "timed out in " + sw.ElapsedMilliseconds + " ms");
            }
        }

        private static async Task MalformedResponse(ApiProviderEnum provider, CancellationToken ct)
        {
            using (StubModelServer server = new StubModelServer(r => new StubReply { RawBody = "{\"choices\": [ this is not json" }))
            using (ISubject subject = Make(provider, server, null))
            {
                SubjectException ex = await TestAssert.ThrowsAsync<SubjectException>(() => subject.SendAsync(Simple("hi"), ct), "malformed").ConfigureAwait(false);
                TestAssert.True(!ex.IsTransient, "malformed is not transient");
            }
            using (StubModelServer server = new StubModelServer(r => new StubReply { RawBody = "{\"unexpected\":true}" }))
            using (ISubject subject = Make(provider, server, null))
            {
                await TestAssert.ThrowsAsync<SubjectException>(() => subject.SendAsync(Simple("hi"), ct), "valid JSON, wrong shape").ConfigureAwait(false);
            }
        }

        private static async Task AuthDefault(ApiProviderEnum provider, CancellationToken ct)
        {
            using (StubModelServer server = new StubModelServer(null))
            using (ISubject subject = Make(provider, server, null))
            {
                await subject.SendAsync(Simple("hi"), ct).ConfigureAwait(false);
                StubRequest r = server.Requests.Single();
                string? value;
                if (provider == ApiProviderEnum.OpenAi)
                {
                    TestAssert.True(r.Headers.TryGetValue("authorization", out value) && value == "Bearer " + _Key, "bearer header");
                    TestAssert.Equal("bearer", subject.Info.Auth!.Mode, "auth mode");
                }
                else if (provider == ApiProviderEnum.Anthropic)
                {
                    TestAssert.True(r.Headers.TryGetValue("x-api-key", out value) && value == _Key, "x-api-key header");
                    TestAssert.True(r.Headers.TryGetValue("anthropic-version", out value) && value == "2023-06-01", "anthropic-version header");
                    TestAssert.True(!r.Headers.ContainsKey("authorization"), "no bearer for anthropic");
                }
                else
                {
                    TestAssert.True(r.Headers.TryGetValue("x-goog-api-key", out value) && value == _Key, "x-goog-api-key header");
                }
                TestAssert.Equal("env:STUB_KEY", subject.Info.Auth!.Source, "auth source");
            }
        }

        private static async Task AuthCustomHeader(ApiProviderEnum provider, CancellationToken ct)
        {
            using (StubModelServer server = new StubModelServer(null))
            using (ISubject subject = Make(provider, server, o =>
            {
                o.AuthMode = AuthModeEnum.Header;
                o.AuthHeader = "X-Custom-Key";
                o.Headers["X-Tenant"] = "tenant-1";
            }))
            {
                await subject.SendAsync(Simple("hi"), ct).ConfigureAwait(false);
                StubRequest r = server.Requests.Single();
                string? value;
                TestAssert.True(r.Headers.TryGetValue("x-custom-key", out value) && value == _Key, "custom auth header");
                TestAssert.True(r.Headers.TryGetValue("x-tenant", out value) && value == "tenant-1", "extra header");
                TestAssert.True(!r.Headers.ContainsKey("authorization"), "no bearer");
                TestAssert.Equal("header", subject.Info.Auth!.Mode, "auth mode");
            }
        }

        private static async Task AuthNone(ApiProviderEnum provider, CancellationToken ct)
        {
            using (StubModelServer server = new StubModelServer(null))
            using (ISubject subject = Make(provider, server, o => o.ApiKey = null))
            {
                await subject.SendAsync(Simple("hi"), ct).ConfigureAwait(false);
                StubRequest r = server.Requests.Single();
                TestAssert.True(!r.Headers.ContainsKey("authorization") && !r.Headers.ContainsKey("x-api-key") && !r.Headers.ContainsKey("x-goog-api-key"), "no auth headers");
                TestAssert.Equal("none", subject.Info.Auth!.Mode, "auth mode none");
            }
        }

        private static async Task SecretNotInErrors(ApiProviderEnum provider, CancellationToken ct)
        {
            using (StubModelServer server = new StubModelServer(r => new StubReply { StatusCode = 401, RawBody = "{\"error\":\"bad key " + _Key + "\"}" }))
            using (ISubject subject = Make(provider, server, null))
            {
                SubjectException ex = await TestAssert.ThrowsAsync<SubjectException>(() => subject.SendAsync(Simple("hi"), ct), "401").ConfigureAwait(false);
                TestAssert.NotContains(ex.Message, _Key, "error message");
                TestAssert.Contains(ex.Message, "***", "scrubbed marker");
            }
        }

        private static async Task SamplingSent(ApiProviderEnum provider, CancellationToken ct)
        {
            using (StubModelServer server = new StubModelServer(null))
            using (ISubject subject = Make(provider, server, null))
            {
                SubjectRequest req = Simple("hi");
                req.Sampling = new SamplingSettings { Temperature = 0.0, TopP = 0.5, MaxTokens = 321, Seed = 99 };
                await subject.SendAsync(req, ct).ConfigureAwait(false);
                string body = server.Requests.Single().RawBody;
                if (provider == ApiProviderEnum.OpenAi)
                {
                    TestAssert.Contains(body, "\"temperature\":0", "temperature");
                    TestAssert.Contains(body, "\"max_tokens\":321", "max_tokens");
                    TestAssert.Contains(body, "\"seed\":99", "seed");
                }
                else if (provider == ApiProviderEnum.Anthropic)
                {
                    TestAssert.Contains(body, "\"temperature\":0", "temperature");
                    TestAssert.Contains(body, "\"max_tokens\":321", "max_tokens");
                }
                else
                {
                    TestAssert.Contains(body, "\"maxOutputTokens\":321", "maxOutputTokens");
                    TestAssert.Contains(body, "\"topP\":0.5", "topP");
                }
            }
        }

        private static Task InfoAndCapabilities(ApiProviderEnum provider, CancellationToken ct)
        {
            using (StubModelServer server = new StubModelServer(null))
            using (ISubject subject = Make(provider, server, null))
            {
                TestAssert.Equal(AccessKindEnum.Api, subject.Info.Access, "access");
                TestAssert.Equal("stub-model", subject.Info.Model, "model");
                TestAssert.True(subject.Capabilities.MultiTurn && subject.Capabilities.SimulatedTools && subject.Capabilities.TokenUsage, "capabilities");
                TestAssert.Equal("native", subject.Info.Tools, "tool mode");
                TestAssert.Contains(subject.Info.Endpoint, "127.0.0.1", "endpoint");
            }
            using (StubModelServer server = new StubModelServer(null))
            using (ISubject subject = Make(provider, server, o => o.EnableTools = false))
            {
                TestAssert.True(!subject.Capabilities.SimulatedTools, "tools off");
            }
            return Task.CompletedTask;
        }

        private static async Task MalformedToolArguments(CancellationToken ct)
        {
            using (StubModelServer server = new StubModelServer(r => new StubReply { ToolCalls = new List<ToolCall> { new ToolCall { Id = "c1", Name = "read_file", ArgumentsJson = "path=a.txt" } } }))
            using (ISubject subject = Make(ApiProviderEnum.OpenAi, server, null))
            {
                SubjectResponse resp = await subject.SendAsync(Simple("hi"), ct).ConfigureAwait(false);
                TestAssert.Equal(1, resp.MalformedToolCalls, "malformed count");
                TestAssert.Equal("path=a.txt", resp.ToolCalls[0].ArgumentsJson, "raw arguments kept");
            }
        }

        // Read as one reply and as a stream that ends with an error, and sent once in both cases.
        private static async Task OllamaFault(string message, string finish, int malformed, CancellationToken ct)
        {
            string body = "{\"error\":{\"message\":\"" + message + "\",\"type\":\"api_error\",\"param\":null,\"code\":null}}";
            foreach (StreamingModeEnum mode in new StreamingModeEnum[] { StreamingModeEnum.Off, StreamingModeEnum.On })
                using (StubModelServer server = new StubModelServer(r => new StubReply { StatusCode = 500, RawBody = body }))
                using (OllamaSubject subject = new OllamaSubject(new ApiSubjectOptions { Provider = ApiProviderEnum.Ollama, Model = "stub-model", Endpoint = server.OpenAiEndpoint, TimeoutSeconds = 10 }))
                {
                    SubjectRequest request = Simple("hi");
                    request.Streaming = mode;
                    SubjectResponse resp = await subject.SendAsync(request, ct).ConfigureAwait(false);
                    TestAssert.Equal(finish, resp.FinishReason, "finish reason, " + mode);
                    TestAssert.Equal("", resp.Content, "content, " + mode);
                    TestAssert.Equal(malformed, resp.MalformedToolCalls, "malformed calls, " + mode);
                    TestAssert.Equal(500, resp.Exchange?.StatusCode, "the exchange is kept, " + mode);
                    TestAssert.Equal(1, server.Requests.Count, "requests, " + mode);
                }
        }

        private static Task OllamaCallTexts()
        {
            string[] calls = new string[]
            {
                "error parsing tool call: invalid character 'a'", "XML syntax error on line 12: unexpected EOF", "expected element type <function> but have <parameter>",
                "failed to parse XML: EOF", "failed to parse JSON: unexpected end of JSON input", "incomplete GLM tool call: read", "mismatched arg_key and arg_value counts: 2 keys, 1 values",
                "empty function name", "invalid arguments in call to tool \"read\": x", "expected 'call:' prefix", "expected '{' in tool call", "tool 'read' not found",
                "llama-server returned invalid tool call arguments for \"read\": x", "ripple: unterminated tool call", "nemochonk: the response ended inside a tool call",
                "failed to parse Laguna JSON tool call: x", "empty Laguna tool call name", "incomplete DeepSeek V4.1 tool call", "invalid DeepSeek V4.1 parameter", "DeepSeek V4.1 parameter \"k\": x",
                "invalid Inkling2 tool call: x", "missing Inkling2 tool name", "parse Glimmer call to \"read\": x"
            };
            string[] others = new string[]
            {
                "EOF", "unexpected end of JSON input", "invalid character 'a' looking for beginning of value", "json: cannot unmarshal string", "DeepSeek V4.1 does not support role x",
                "Failed to parse tool call arguments as JSON", "The model produced output that does not match the expected peg-native format", "cannot load model: failed to parse JSON: x",
                "model runner has unexpectedly stopped", "empty function name in the request"
            };
            using (FaultSubject subject = new FaultSubject())
            {
                foreach (string text in calls.Concat(others))
                {
                    bool call = calls.Contains(text);
                    string json = "{\"error\":{\"message\":" + System.Text.Json.Nodes.JsonValue.Create(text)!.ToJsonString(new System.Text.Json.JsonSerializerOptions { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }) + "}}";
                    SubjectResponse? reply = subject.Ask(new SubjectException("ollama returned HTTP 500: " + json, 500, true) { Failure = SubjectFailureEnum.HttpStatus });
                    TestAssert.True(call ? reply?.FinishReason == "malformed_tool_call" && reply.MalformedToolCalls == 1 : reply == null, "a reply: " + text);
                    SubjectResponse? late = subject.Ask(new SubjectException("ollama reported an error in the stream: " + text, null, true) { Failure = SubjectFailureEnum.StreamError });
                    TestAssert.True(call == (late != null), "a stream: " + text);
                    TestAssert.True(subject.Ask(new SubjectException("ollama returned HTTP 400: " + json, 400, false) { Failure = SubjectFailureEnum.HttpStatus }) == null, "another status: " + text);
                }
            }
            return Task.CompletedTask;
        }

        private static async Task OllamaServerErrors(CancellationToken ct)
        {
            const string repeat = "{\"error\":{\"message\":\"prediction aborted, token repeat limit reached\"}}";
            using (StubModelServer server = new StubModelServer(r => new StubReply { StatusCode = 500, RawBody = "{\"error\":{\"message\":\"model runner has unexpectedly stopped\"}}" }))
            using (OllamaSubject subject = new OllamaSubject(new ApiSubjectOptions { Provider = ApiProviderEnum.Ollama, Model = "stub-model", Endpoint = server.OpenAiEndpoint, TimeoutSeconds = 10 }))
            {
                SubjectException ex = await TestAssert.ThrowsAsync<SubjectException>(() => subject.SendAsync(Simple("hi"), ct), "a stopped runner").ConfigureAwait(false);
                TestAssert.True(ex.IsTransient, "a stopped runner is tried again");
            }
            using (StubModelServer server = new StubModelServer(r => new StubReply { StatusCode = 400, RawBody = repeat }))
            using (OllamaSubject subject = new OllamaSubject(new ApiSubjectOptions { Provider = ApiProviderEnum.Ollama, Model = "stub-model", Endpoint = server.OpenAiEndpoint, TimeoutSeconds = 10 }))
                await TestAssert.ThrowsAsync<SubjectException>(() => subject.SendAsync(Simple("hi"), ct), "another status").ConfigureAwait(false);
            using (StubModelServer server = new StubModelServer(r => new StubReply { StatusCode = 500, RawBody = repeat }))
            using (ISubject subject = Make(ApiProviderEnum.OpenAi, server, null))
                await TestAssert.ThrowsAsync<SubjectException>(() => subject.SendAsync(Simple("hi"), ct), "another provider").ConfigureAwait(false);
        }

        private static Task OllamaFaultKinds()
        {
            using (FaultSubject subject = new FaultSubject())
            {
                TestAssert.Throws<ArgumentNullException>(() => subject.Ask(null!), "null failure");
                // A stream has sent its status before the model starts to repeat itself.
                SubjectException late = new SubjectException("ollama reported an error in the stream: prediction aborted, token repeat limit reached", 500, true) { Failure = SubjectFailureEnum.StreamError };
                TestAssert.Equal("repetition", subject.Ask(late)?.FinishReason, "an error within a stream");
                TestAssert.True(subject.Ask(new SubjectException("prediction aborted, token repeat limit reached", null, true) { Failure = SubjectFailureEnum.Connection }) == null, "a failed connection");
            }
            return Task.CompletedTask;
        }

        private static async Task GeminiQueryAuth(CancellationToken ct)
        {
            using (StubModelServer server = new StubModelServer(null))
            using (ISubject subject = Make(ApiProviderEnum.Gemini, server, o => o.AuthMode = AuthModeEnum.Query))
            {
                await subject.SendAsync(Simple("hi"), ct).ConfigureAwait(false);
                StubRequest r = server.Requests.Single();
                TestAssert.Contains(r.Query, "key=", "query key");
                TestAssert.True(!r.Headers.ContainsKey("x-goog-api-key"), "no header in query mode");
                TestAssert.Equal("query", subject.Info.Auth!.Mode, "auth mode");
            }
        }

        private static async Task AnthropicThinking(CancellationToken ct)
        {
            using (StubModelServer server = new StubModelServer(null))
            using (ISubject subject = Make(ApiProviderEnum.Anthropic, server, null))
            {
                SubjectRequest req = Simple("hi");
                req.Sampling = new SamplingSettings { Temperature = 0.0, ReasoningEffort = "medium", MaxTokens = 1000 };
                await subject.SendAsync(req, ct).ConfigureAwait(false);
                string body = server.Requests.Single().RawBody;
                TestAssert.Contains(body, "\"budget_tokens\":4096", "thinking budget");
                TestAssert.NotContains(body, "\"temperature\"", "no temperature with thinking");
            }
        }
    }
}
