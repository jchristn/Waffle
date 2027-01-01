namespace Test.Shared.Hosting
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Net.Http;
    using System.Text.Json;
    using System.Text.Json.Nodes;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Touchstone.Core;
    using Waffle.Cases;
    using Waffle.Execution;
    using Waffle.Hosting;
    using Waffle.Judging;
    using Waffle.Reporting;
    using Waffle.Subjects;
    using Waffle.Subjects.Api;

    /// <summary>
    /// How reasoning effort, sampling and signed reasoning are sent to each provider.
    /// </summary>
    public static class ReasoningTests
    {
        private const string _Suite = "Reasoning-Requests";
        private const string _AnthropicCall = "[{\"type\":\"thinking\",\"thinking\":\"\",\"signature\":\"sig+/=1\"},{\"type\":\"redacted_thinking\",\"data\":\"zz\"},{\"type\":\"text\",\"text\":\"Reading.\"},{\"type\":\"tool_use\",\"id\":\"t1\",\"name\":\"read\",\"input\":{\"path\":\"a\"}}]";
        private const string _GeminiCall = "[{\"text\":\"Reading.\"},{\"functionCall\":{\"name\":\"read\",\"args\":{\"path\":\"a\"}},\"thoughtSignature\":\"sig+/=1\"},{\"functionCall\":{\"name\":\"list\",\"args\":{}}}]";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Reasoning effort, sampling and signed reasoning", new List<TestCaseDescriptor>
            {
                new TestCaseDescriptor(_Suite, "EffortByModel", "Each Claude generation gets the thinking form it accepts", EffortByModelAsync),
                new TestCaseDescriptor(_Suite, "TokenRoom", "Models that think get room for it unless the user set a limit", TokenRoomAsync),
                new TestCaseDescriptor(_Suite, "Sampling", "Waffle's own temperature is left out where refused, the user's is sent", SamplingAsync),
                new TestCaseDescriptor(_Suite, "JudgeTemperature", "The judge sends temperature 0 only to models that accept it", JudgeTemperatureAsync),
                new TestCaseDescriptor(_Suite, "AnthropicReplay", "Signed thinking goes back unchanged with tool results, streamed or not", ct => ReplayAsync("anthropic", ct)),
                new TestCaseDescriptor(_Suite, "GeminiReplay", "Thought signatures go back on their parts, streamed or not", ct => ReplayAsync("gemini", ct)),
                new TestCaseDescriptor(_Suite, "ToolLoop", "The tool loop sends signed reasoning back and keeps it out of the transcript", ToolLoopAsync),
                new TestCaseDescriptor(_Suite, "NotReplayed", "Unsigned, unfinished or malformed replies are rebuilt", NotReplayedAsync),
                new TestCaseDescriptor(_Suite, "BadProviderContent", "Invalid provider content falls back to the message text", BadProviderContentAsync),
                new TestCaseDescriptor(_Suite, "OpenAiReplay", "Reasoning goes back with a tool call under the name it came with, streamed or not", OpenAiReplayAsync),
                new TestCaseDescriptor(_Suite, "OpenAiToolLoop", "The tool loop sends the reasoning of Ollama back and keeps it out of the transcript", OpenAiToolLoopAsync),
                new TestCaseDescriptor(_Suite, "OpenAiNotReplayed", "Without a tool call, reasoning or valid content nothing is added to a message", OpenAiNotReplayedAsync)
            });
        }

        private static ApiSubjectBase Subject(string provider, string model, HttpMessageHandler handler)
        {
            ApiSubjectOptions o = new ApiSubjectOptions { Endpoint = new Uri("http://model.test/v1"), Model = model, ApiKey = "k", Transport = new HandlerTransport(handler) };
            return provider == "gemini" ? new GeminiSubject(o) : new AnthropicSubject(o);
        }

        private static JsonObject Body(string model, SamplingSettings? sampling)
        {
            using (ScriptedHandler h = new ScriptedHandler(n => throw new InvalidOperationException("No request expected.")))
            using (AnthropicSubject s = (AnthropicSubject)Subject("anthropic", model, h))
            {
                SubjectRequest r = Ask();
                r.Sampling = sampling!;
                return (JsonObject)JsonNode.Parse(s.BuildBody(r))!;
            }
        }

        private static SubjectRequest Ask()
        {
            return new SubjectRequest { Messages = new List<ChatMessage> { new ChatMessage { Role = MessageRoleEnum.User, Content = "Hi" } } };
        }

        private static string Reply(string provider, string content)
        {
            return provider == "gemini"
                ? "{\"candidates\":[{\"finishReason\":\"STOP\",\"content\":{\"role\":\"model\",\"parts\":" + content + "}}]}"
                : "{\"model\":\"m\",\"stop_reason\":\"tool_use\",\"content\":" + content + ",\"usage\":{\"input_tokens\":1,\"output_tokens\":9,\"output_tokens_details\":{\"thinking_tokens\":7}}}";
        }

        private static HttpResponseMessage Json(string body)
        {
            return ScriptedHandler.Reply(200, "application/json", new List<ScriptedChunk> { ScriptedChunk.Text(body) });
        }

        private static HttpResponseMessage Stream(string provider)
        {
            List<string> events = new List<string>();
            if (provider == "gemini")
            {
                foreach (JsonNode? part in (JsonArray)JsonNode.Parse(_GeminiCall)!) events.Add("data: {\"candidates\":[{\"content\":{\"parts\":[" + part!.ToJsonString() + "]}}]}\n\n");
                events.Add("data: {\"candidates\":[{\"finishReason\":\"STOP\"}]}\n\n");
            }
            else
            {
                events.Add("data: {\"type\":\"message_start\",\"message\":{\"model\":\"m\",\"content\":[],\"usage\":{\"input_tokens\":1}}}\n\n");
                events.Add("data: {\"type\":\"content_block_start\",\"index\":0,\"content_block\":{\"type\":\"thinking\",\"thinking\":\"\",\"signature\":\"\"}}\n\n");
                events.Add("data: {\"type\":\"content_block_delta\",\"index\":0,\"delta\":{\"type\":\"signature_delta\",\"signature\":\"sig+/=1\"}}\n\n");
                events.Add("data: {\"type\":\"content_block_start\",\"index\":1,\"content_block\":{\"type\":\"redacted_thinking\",\"data\":\"zz\"}}\n\n");
                events.Add("data: {\"type\":\"content_block_start\",\"index\":2,\"content_block\":{\"type\":\"text\",\"text\":\"\"}}\n\n");
                events.Add("data: {\"type\":\"content_block_delta\",\"index\":2,\"delta\":{\"type\":\"text_delta\",\"text\":\"Reading.\"}}\n\n");
                events.Add("data: {\"type\":\"content_block_start\",\"index\":3,\"content_block\":{\"type\":\"tool_use\",\"id\":\"t1\",\"name\":\"read\",\"input\":{}}}\n\n");
                events.Add("data: {\"type\":\"content_block_delta\",\"index\":3,\"delta\":{\"type\":\"input_json_delta\",\"partial_json\":\"{\\\"path\\\":\\\"a\\\"}\"}}\n\n");
                events.Add("data: {\"type\":\"message_delta\",\"delta\":{\"stop_reason\":\"tool_use\"},\"usage\":{\"output_tokens\":9}}\n\n");
                events.Add("data: {\"type\":\"message_stop\"}\n\n");
            }
            return ScriptedHandler.Reply(200, "text/event-stream", events.Select(e => ScriptedChunk.Text(e)));
        }

        private static Task EffortByModelAsync(CancellationToken token)
        {
            string[] adaptive = new string[] { "claude-opus-4-6", "claude-sonnet-4-6", "claude-opus-4-7", "claude-opus-4-8", "claude-opus-5", "claude-sonnet-5", "claude-haiku-5-5", "claude-opus-5-6", "claude-fable-5-2", "claude-mythos-preview", "global.anthropic.claude-opus-5-6-v1:0", "anthropic/claude-opus-4.6", "claude-next-11", "CLAUDE-OPUS-5" };
            string[] budget = new string[] { "claude-haiku-4-5", "claude-haiku-4-5-20251001", "claude-opus-4-5@20251101", "claude-sonnet-4-20250514", "claude-opus-4-1-20250805", "claude-3-7-sonnet-20250219", "claude-3-5-haiku-20241022", "claude-2.1", "claude-instant-1", "anthropic/claude-sonnet-4.5", "kimi-k2", "glm-5" };
            foreach (string model in adaptive)
            {
                foreach (string effort in new string[] { "low", "medium", "high", "xhigh", "max", " High " })
                {
                    JsonObject body = Body(model, new SamplingSettings { ReasoningEffort = effort, Temperature = 0.5 });
                    CoreAssert.Equal("adaptive", (string?)body["thinking"]!["type"], model);
                    CoreAssert.Equal(effort.Trim().ToLowerInvariant(), (string?)body["output_config"]!["effort"], model);
                    CoreAssert.True(body["thinking"]!["budget_tokens"] == null && body["temperature"] == null, model + " got a field it refuses");
                }
                foreach (string? effort in new string?[] { null, "", "none", "minimal", "extreme" })
                {
                    JsonObject body = Body(model, new SamplingSettings { ReasoningEffort = effort });
                    CoreAssert.True(body["thinking"] == null && body["output_config"] == null, model + " with effort " + effort);
                }
            }
            foreach (string model in budget)
            {
                JsonObject body = Body(model, new SamplingSettings { ReasoningEffort = "medium" });
                CoreAssert.Equal("enabled", (string?)body["thinking"]!["type"], model);
                CoreAssert.Equal(4096, (int)body["thinking"]!["budget_tokens"]!, model);
                CoreAssert.True(body["output_config"] == null, model + " got an effort");
            }
            return Task.CompletedTask;
        }

        private static Task TokenRoomAsync(CancellationToken token)
        {
            CoreAssert.Equal(16096, (int)Body("claude-opus-5-6", null)["max_tokens"]!, "a current model without settings");
            CoreAssert.Equal(8192, (int)Body("claude-opus-5-6", new SamplingSettings { ReasoningEffort = "low" })["max_tokens"]!, "low");
            CoreAssert.Equal(64096, (int)Body("claude-opus-5-6", new SamplingSettings { ReasoningEffort = "max" })["max_tokens"]!, "max");
            CoreAssert.Equal(500, (int)Body("claude-opus-5-6", new SamplingSettings { MaxTokens = 500, ReasoningEffort = "max" })["max_tokens"]!, "a limit set by the user");
            CoreAssert.Equal(4096, (int)Body("claude-haiku-4-5", null)["max_tokens"]!, "an older model");
            return Task.CompletedTask;
        }

        private static Task SamplingAsync(CancellationToken token)
        {
            foreach (string model in new string[] { "claude-opus-4-7", "claude-opus-5-6", "claude-mythos-preview", "claude-opus-4-6", "claude-haiku-4-5", "kimi-k2" })
            {
                bool accepts = model == "claude-opus-4-6" || model == "claude-haiku-4-5" || model == "kimi-k2";
                using (ScriptedHandler h = new ScriptedHandler(n => Json("{}")))
                using (ApiSubjectBase s = Subject("anthropic", model, h)) CoreAssert.Equal(accepts, s.Capabilities.Sampling, model);
                CoreAssert.Equal(0.5, (double)Body(model, new SamplingSettings { Temperature = 0.5 })["temperature"]!, model + " with the user's value");
            }
            using (ScriptedHandler h = new ScriptedHandler(n => Json("{}")))
            using (ApiSubjectBase s = Subject("gemini", "gemini-3-pro", h)) CoreAssert.True(s.Capabilities.Sampling, "gemini");
            return Task.CompletedTask;
        }

        private static async Task JudgeTemperatureAsync(CancellationToken token)
        {
            foreach (string model in new string[] { "claude-opus-5-6", "claude-haiku-4-5" })
            {
                using (ScriptedHandler h = new ScriptedHandler(n => Json(Reply("anthropic", "[{\"type\":\"text\",\"text\":\"EVIDENCE: fine\\nVERDICT: pass\"}]"))))
                using (SubjectJudge judge = new SubjectJudge(Subject("anthropic", model, h), new JudgeOptions()))
                {
                    JudgeVerdict v = await judge.EvaluateAsync(new JudgeRequest(), token).ConfigureAwait(false);
                    CoreAssert.True(v.Passed, "verdict");
                    CoreAssert.Equal(model == "claude-haiku-4-5", h.Bodies[0].Contains("\"temperature\":0", StringComparison.Ordinal), model);
                }
            }
        }

        private static async Task ReplayAsync(string provider, CancellationToken token)
        {
            string content = provider == "gemini" ? _GeminiCall : _AnthropicCall;
            foreach (bool streamed in new bool[] { false, true })
            {
                using (ScriptedHandler h = new ScriptedHandler(n => n == 0 && streamed ? Stream(provider) : Json(Reply(provider, content))))
                using (ApiSubjectBase s = Subject(provider, "claude-opus-5-6", h))
                {
                    SubjectRequest r = Ask();
                    r.Streaming = streamed ? StreamingModeEnum.On : StreamingModeEnum.Off;
                    SubjectResponse first = await s.SendAsync(r, token).ConfigureAwait(false);
                    CoreAssert.True(JsonNode.DeepEquals(JsonNode.Parse(content), JsonNode.Parse(first.ProviderContent ?? "null")), "kept content: " + first.ProviderContent);
                    if (provider == "anthropic" && !streamed) CoreAssert.Equal(7L, first.Usage!.ReasoningTokens, "thinking tokens");
                    r.Streaming = StreamingModeEnum.Off;
                    r.Messages.Add(new ChatMessage { Role = MessageRoleEnum.Assistant, Content = first.Content, ToolCalls = first.ToolCalls, ProviderContent = first.ProviderContent });
                    r.Messages.Add(new ChatMessage { Role = MessageRoleEnum.Tool, Content = "text", ToolCallId = first.ToolCalls[0].Id });
                    await s.SendAsync(r, token).ConfigureAwait(false);
                    JsonNode sent = JsonNode.Parse(h.Bodies[1])!;
                    JsonArray messages = (JsonArray)(provider == "gemini" ? sent["contents"] : sent["messages"])!;
                    CoreAssert.Equal(3, messages.Count, "messages");
                    CoreAssert.True(JsonNode.DeepEquals(JsonNode.Parse(content), messages[1]![provider == "gemini" ? "parts" : "content"]), "sent back: " + messages[1]!.ToJsonString());
                    if (provider == "gemini") CoreAssert.Equal("read", (string?)messages[2]!["parts"]![0]!["functionResponse"]!["name"], "tool name");
                }
            }
        }

        private static async Task ToolLoopAsync(CancellationToken token)
        {
            CaseInstance testCase = new CaseInstance();
            SessionScript session = new SessionScript { Tools = new ToolEnvironment { Files = new Dictionary<string, string> { { "a", "text" } } } };
            session.Turns.Add(new TurnScript { User = "Read it." });
            session.Turns.Add(new TurnScript { User = "Again." });
            testCase.Sessions = new List<SessionScript> { session };
            using (ScriptedHandler h = new ScriptedHandler(n => Json(Reply("anthropic", n == 0 ? _AnthropicCall : "[{\"type\":\"text\",\"text\":\"Done.\"}]"))))
            using (ApiSubjectBase s = Subject("anthropic", "claude-opus-5-6", h))
            {
                RequestGateway gateway = new RequestGateway(s, new RateLimiter(null), new RunBudget(null, null, null), 0, 0);
                TrialOutcome outcome = await TrialRunner.RunAsync(testCase, gateway, new TrialRunSettings { MaxToolIterations = 5 }, token).ConfigureAwait(false);
                CoreAssert.True(outcome.Error == null, "error: " + outcome.Error);
                CoreAssert.Equal(3, h.Bodies.Count, "requests");
                // The same turn, and then the next one.
                foreach (int request in new int[] { 1, 2 })
                    CoreAssert.True(JsonNode.DeepEquals(JsonNode.Parse(_AnthropicCall), JsonNode.Parse(h.Bodies[request])!["messages"]![1]!["content"]), "request " + request + ": " + h.Bodies[request]);
                string saved = JsonSerializer.Serialize(outcome.Transcript.Sessions[0].Messages, ReportJsonContext.Default.ListChatMessage);
                CoreAssert.True(saved.Contains("Reading.", StringComparison.Ordinal) && !saved.Contains("sig+", StringComparison.Ordinal) && !saved.Contains("roviderContent", StringComparison.Ordinal), saved);
            }
        }

        private static async Task NotReplayedAsync(CancellationToken token)
        {
            string[] contents = new string[]
            {
                "[{\"type\":\"text\",\"text\":\"a\"}]",
                "[{\"type\":\"thinking\",\"thinking\":\"t\",\"signature\":\"s\"}]",
                "[{\"type\":\"thinking\",\"thinking\":\"t\",\"signature\":\"s\"},{\"type\":\"tool_use\",\"id\":\"t1\",\"name\":\"read\",\"input\":\"{bad\"}]",
                "[{\"type\":\"thinking\",\"thinking\":\"t\",\"signature\":\"s\"},{\"type\":\"tool_use\",\"name\":\"read\",\"input\":{}}]"
            };
            foreach (string content in contents)
            {
                using (ScriptedHandler h = new ScriptedHandler(n => Json(Reply("anthropic", content))))
                using (ApiSubjectBase s = Subject("anthropic", "claude-opus-5-6", h))
                    CoreAssert.True((await s.SendAsync(Ask(), token).ConfigureAwait(false)).ProviderContent == null, content);
            }
        }

        private static OpenAiCompatibleSubject Compatible(bool ollama, HttpMessageHandler handler)
        {
            ApiSubjectOptions o = new ApiSubjectOptions { Endpoint = new Uri("http://model.test/v1"), Model = "m", ApiKey = ollama ? null : "k", Transport = new HandlerTransport(handler) };
            return ollama ? new OllamaSubject(o) : new OpenAiCompatibleSubject(o);
        }

        private static string Completion(string message)
        {
            return "{\"model\":\"m\",\"choices\":[{\"index\":0,\"finish_reason\":\"stop\",\"message\":" + message + "}],\"usage\":{\"prompt_tokens\":9,\"completion_tokens\":9}}";
        }

        private static string CallWith(string fields)
        {
            return "{\"role\":\"assistant\",\"content\":\"\"," + fields + "\"tool_calls\":[{\"id\":\"t1\",\"type\":\"function\",\"function\":{\"name\":\"read_file\",\"arguments\":\"{\\\"path\\\":\\\"a\\\"}\"}}]}";
        }

        private static async Task OpenAiReplayAsync(CancellationToken token)
        {
            foreach (bool ollama in new bool[] { false, true })
            foreach (string field in new string[] { "reasoning", "reasoning_content" })
            foreach (bool streamed in new bool[] { false, true })
            {
                string what = field + (streamed ? " streamed" : "") + (ollama ? " ollama" : "");
                HttpResponseMessage First()
                {
                    if (!streamed) return Json(Completion(CallWith("\"" + field + "\":\"Plan \\\"A\\\", then B.\",")));
                    return ScriptedHandler.Reply(200, "text/event-stream", new List<ScriptedChunk>
                    {
                        ScriptedChunk.Text("data: {\"choices\":[{\"index\":0,\"delta\":{\"" + field + "\":\"Plan \\\"A\\\",\"}}]}\n\n"),
                        ScriptedChunk.Text("data: {\"choices\":[{\"index\":0,\"delta\":{\"" + field + "\":\" then B.\"}}]}\n\n"),
                        ScriptedChunk.Text("data: {\"choices\":[{\"index\":0,\"delta\":{\"tool_calls\":[{\"index\":0,\"id\":\"t1\",\"function\":{\"name\":\"read_file\",\"arguments\":\"{}\"}}]}}]}\n\n"),
                        ScriptedChunk.Text("data: {\"choices\":[{\"index\":0,\"delta\":{},\"finish_reason\":\"tool_calls\"}]}\n\ndata: [DONE]\n\n")
                    });
                }
                using (ScriptedHandler h = new ScriptedHandler(n => n == 0 ? First() : Json(Completion("{\"content\":\"Done.\"}"))))
                using (OpenAiCompatibleSubject s = Compatible(ollama, h))
                {
                    SubjectRequest r = Ask();
                    r.Streaming = streamed ? StreamingModeEnum.On : StreamingModeEnum.Off;
                    SubjectResponse first = await s.SendAsync(r, token).ConfigureAwait(false);
                    CoreAssert.Equal("Plan \"A\", then B.", first.Reasoning, what);
                    r.Streaming = StreamingModeEnum.Off;
                    r.Messages.Add(new ChatMessage { Role = MessageRoleEnum.Assistant, Content = first.Content, ToolCalls = first.ToolCalls, ProviderContent = first.ProviderContent });
                    r.Messages.Add(new ChatMessage { Role = MessageRoleEnum.Tool, Content = "text", ToolCallId = first.ToolCalls[0].Id });
                    await s.SendAsync(r, token).ConfigureAwait(false);
                    JsonObject sent = (JsonObject)JsonNode.Parse(h.Bodies[1])!["messages"]![1]!;
                    CoreAssert.Equal("Plan \"A\", then B.", (string?)sent[field], what + ": " + sent.ToJsonString());
                    CoreAssert.True(!sent.ContainsKey(field == "reasoning" ? "reasoning_content" : "reasoning"), what + " got both names");
                    CoreAssert.Equal("t1", (string?)sent["tool_calls"]![0]!["id"], what);
                }
            }
        }

        private static async Task OpenAiToolLoopAsync(CancellationToken token)
        {
            CaseInstance testCase = new CaseInstance();
            SessionScript session = new SessionScript { Tools = new ToolEnvironment { Files = new Dictionary<string, string> { { "a", "text" } } } };
            session.Turns.Add(new TurnScript { User = "Read it twice." });
            testCase.Sessions = new List<SessionScript> { session };
            using (ScriptedHandler h = new ScriptedHandler(n => Json(Completion(n < 2 ? CallWith("\"reasoning\":\"secret plan " + n + "\",") : "{\"content\":\"Done.\",\"reasoning\":\"secret end\"}"))))
            using (OpenAiCompatibleSubject s = Compatible(true, h))
            {
                RequestGateway gateway = new RequestGateway(s, new RateLimiter(null), new RunBudget(null, null, null), 0, 0);
                TrialOutcome outcome = await TrialRunner.RunAsync(testCase, gateway, new TrialRunSettings { MaxToolIterations = 5 }, token).ConfigureAwait(false);
                CoreAssert.True(outcome.Error == null, "error: " + outcome.Error);
                CoreAssert.Equal(3, h.Bodies.Count, "requests");
                JsonNode last = JsonNode.Parse(h.Bodies[2])!["messages"]!;
                CoreAssert.Equal("secret plan 0", (string?)last[1]!["reasoning"], h.Bodies[2]);
                CoreAssert.Equal("secret plan 1", (string?)last[3]!["reasoning"], h.Bodies[2]);
                string saved = JsonSerializer.Serialize(outcome.Transcript.Sessions[0].Messages, ReportJsonContext.Default.ListChatMessage);
                CoreAssert.True(!saved.Contains("secret", StringComparison.Ordinal), saved);
            }
        }

        private static async Task OpenAiNotReplayedAsync(CancellationToken token)
        {
            foreach (string message in new string[] { "{\"content\":\"a\",\"reasoning\":\"r\"}", CallWith(""), CallWith("\"reasoning\":\"\","), CallWith("\"reasoning\":null,"), CallWith("\"reasoning\":{\"x\":1},") })
            {
                using (ScriptedHandler h = new ScriptedHandler(n => Json(Completion(message))))
                using (OpenAiCompatibleSubject s = Compatible(true, h))
                    CoreAssert.True((await s.SendAsync(Ask(), token).ConfigureAwait(false)).ProviderContent == null, message);
            }
            foreach (string? bad in new string?[] { null, "", "nope", "{}", "[]", "[1]", "[{}]", "[{\"reasoning\":1}]", "[{\"reasoning\":\"\"}]", "[{\"role\":\"system\"}]", _AnthropicCall })
            {
                using (ScriptedHandler h = new ScriptedHandler(n => Json("{}")))
                using (OpenAiCompatibleSubject s = Compatible(true, h))
                {
                    SubjectRequest r = Ask();
                    r.Messages.Add(new ChatMessage { Role = MessageRoleEnum.Assistant, ToolCalls = new List<ToolCall> { new ToolCall { Id = "t1", Name = "read" } }, ProviderContent = bad });
                    JsonObject sent = (JsonObject)JsonNode.Parse(s.BuildBody(r))!["messages"]![1]!;
                    CoreAssert.True(sent.Count == 3 && (string?)sent["role"] == "assistant", bad + " gave " + sent.ToJsonString());
                }
            }
        }

        private static Task BadProviderContentAsync(CancellationToken token)
        {
            foreach (string? bad in new string?[] { null, "", "nope", "{}", "[]", "[1]", "[{\"type\":\"text\",\"text\":\"x\"},null]" })
            {
                using (ScriptedHandler h = new ScriptedHandler(n => Json("{}")))
                using (AnthropicSubject s = (AnthropicSubject)Subject("anthropic", "claude-opus-5-6", h))
                {
                    SubjectRequest r = Ask();
                    r.Messages.Add(new ChatMessage { Role = MessageRoleEnum.Assistant, Content = "said", ProviderContent = bad });
                    JsonArray content = (JsonArray)JsonNode.Parse(s.BuildBody(r))!["messages"]![1]!["content"]!;
                    CoreAssert.True(content.Count == 1 && (string?)content[0]!["text"] == "said", bad + " gave " + content.ToJsonString());
                }
            }
            return Task.CompletedTask;
        }
    }
}
