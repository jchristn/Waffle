namespace Test.Shared.Hosting
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Net.Http;
    using System.Text;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Touchstone.Core;
    using Waffle.Cases;
    using Waffle.Exceptions;
    using Waffle.Hosting;
    using Waffle.Subjects;
    using Waffle.Subjects.Api;

    /// <summary>
    /// Transport, streaming, timeouts and attempt measurements of the API subjects.
    /// </summary>
    public static class StreamingTests
    {
        private const string _Suite = "Streaming";
        private const string _Secret = "canary-key-123456";
        private static readonly string[] _Providers = new string[] { "openai", "anthropic", "gemini" };

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            List<TestCaseDescriptor> cases = new List<TestCaseDescriptor>();
            foreach (string p in _Providers)
            {
                string provider = p;
                cases.Add(new TestCaseDescriptor(_Suite, provider + "Equal", provider + ": streamed and complete replies give the same response at every chunk size", ct => EqualAsync(provider, ct)));
                cases.Add(new TestCaseDescriptor(_Suite, provider + "CutShort", provider + ": a stream that ends early is a transient failure", ct => CutShortAsync(provider, ct)));
                cases.Add(new TestCaseDescriptor(_Suite, provider + "Break", provider + ": a broken connection is a transient failure with measurements", ct => BreakAsync(provider, ct)));
                cases.Add(new TestCaseDescriptor(_Suite, provider + "Fallback", provider + ": Auto repeats without streaming once and remembers; On fails", ct => FallbackAsync(provider, ct)));
                cases.Add(new TestCaseDescriptor(_Suite, provider + "Capture", provider + ": bodies are kept only on request and never contain the key", ct => CaptureAsync(provider, ct)));
            }
            cases.Add(new TestCaseDescriptor(_Suite, "StreamErrors", "Errors inside a stream keep their status and decide whether to retry", StreamErrorsAsync));
            cases.Add(new TestCaseDescriptor(_Suite, "ToolCallNumbering", "Tool calls survive missing, repeated and reused indexes", ToolCallNumberingAsync));
            cases.Add(new TestCaseDescriptor(_Suite, "BadToolArguments", "Invalid streamed tool arguments count as malformed", BadToolArgumentsAsync));
            cases.Add(new TestCaseDescriptor(_Suite, "IgnoredStream", "An endpoint that answers with plain JSON is read normally", IgnoredStreamAsync));
            cases.Add(new TestCaseDescriptor(_Suite, "FirstOutputTimeout", "No output in time is a first output timeout, and pings do not count", ct => TimeoutAsync(SubjectFailureEnum.FirstOutputTimeout, ct)));
            cases.Add(new TestCaseDescriptor(_Suite, "IdleTimeout", "Silence after output is an idle timeout", ct => TimeoutAsync(SubjectFailureEnum.IdleTimeout, ct)));
            cases.Add(new TestCaseDescriptor(_Suite, "AttemptTimeout", "The attempt timeout covers the whole stream", ct => TimeoutAsync(SubjectFailureEnum.Timeout, ct)));
            cases.Add(new TestCaseDescriptor(_Suite, "CallerCancel", "Canceling by the caller is a cancellation, never a timeout", CallerCancelAsync));
            cases.Add(new TestCaseDescriptor(_Suite, "Timing", "First output, gaps and totals match the scripted delays", TimingAsync));
            cases.Add(new TestCaseDescriptor(_Suite, "HandlerOwnership", "Disposing a subject leaves the host's handler open", HandlerOwnershipAsync));
            return new TestSuiteDescriptor(_Suite, "Transport, streaming and timeouts", cases);
        }

        internal static string Complete(string provider)
        {
            switch (provider)
            {
                case "openai": return "{\"id\":\"c1\",\"model\":\"m-1\",\"choices\":[{\"index\":0,\"finish_reason\":\"tool_calls\",\"message\":{\"role\":\"assistant\",\"content\":\"Héllo 世界 🙂\",\"reasoning_content\":\"think\",\"tool_calls\":[{\"id\":\"t1\",\"type\":\"function\",\"function\":{\"name\":\"read\",\"arguments\":\"{\\\"path\\\":\\\"a b\\\"}\"}},{\"id\":\"t2\",\"type\":\"function\",\"function\":{\"name\":\"list\",\"arguments\":\"{}\"}}]}}],\"usage\":{\"prompt_tokens\":21,\"completion_tokens\":9,\"prompt_tokens_details\":{\"cached_tokens\":4},\"completion_tokens_details\":{\"reasoning_tokens\":3}}}";
                case "anthropic": return "{\"id\":\"c1\",\"type\":\"message\",\"model\":\"m-1\",\"stop_reason\":\"tool_use\",\"content\":[{\"type\":\"thinking\",\"thinking\":\"think\",\"signature\":\"s\"},{\"type\":\"text\",\"text\":\"Héllo 世界 🙂\"},{\"type\":\"tool_use\",\"id\":\"t1\",\"name\":\"read\",\"input\":{\"path\":\"a b\"}},{\"type\":\"tool_use\",\"id\":\"t2\",\"name\":\"list\",\"input\":{}}],\"usage\":{\"input_tokens\":21,\"output_tokens\":9,\"cache_read_input_tokens\":4,\"cache_creation_input_tokens\":2}}";
                default: return "{\"modelVersion\":\"m-1\",\"candidates\":[{\"finishReason\":\"STOP\",\"content\":{\"role\":\"model\",\"parts\":[{\"text\":\"think\",\"thought\":true},{\"text\":\"Héllo 世界 🙂\"},{\"functionCall\":{\"name\":\"read\",\"args\":{\"path\":\"a b\"}}},{\"functionCall\":{\"name\":\"list\",\"args\":{}}}]}}],\"usageMetadata\":{\"promptTokenCount\":21,\"candidatesTokenCount\":9,\"cachedContentTokenCount\":4,\"thoughtsTokenCount\":3}}";
            }
        }

        internal static List<string> Events(string provider)
        {
            switch (provider)
            {
                case "openai":
                    return new List<string>
                    {
                        ": keep-alive\n\n",
                        "data: {\"id\":\"c1\",\"model\":\"m-1\",\"choices\":[{\"index\":0,\"delta\":{\"role\":\"assistant\",\"content\":\"\"},\"finish_reason\":null}]}\n\n",
                        "data: {\"choices\":[{\"index\":0,\"delta\":{\"reasoning_content\":\"think\"}}]}\n\n",
                        "data: {\"choices\":[{\"index\":0,\"delta\":{\"content\":\"Héllo \"}}]}\r\n\r\n",
                        "data:{\"choices\":[{\"index\":0,\"delta\":{\"content\":\"世界 🙂\"}}]}\n\n",
                        "data: {\"choices\":[{\"index\":0,\"delta\":{\"tool_calls\":[{\"index\":0,\"id\":\"t1\",\"type\":\"function\",\"function\":{\"name\":\"read\",\"arguments\":\"\"}}]}}]}\n\n",
                        "data: {\"choices\":[{\"index\":0,\"delta\":{\"tool_calls\":[{\"index\":0,\"function\":{\"arguments\":\"{\\\"path\\\":\"}}]}}]}\n\n",
                        "data: {\"choices\":[{\"index\":0,\"delta\":{\"tool_calls\":[{\"index\":0,\"function\":{\"arguments\":\"\\\"a b\\\"}\"}}]}}]}\n\n",
                        "data: {\"choices\":[{\"index\":0,\"delta\":{\"tool_calls\":[{\"index\":1,\"id\":\"t2\",\"function\":{\"name\":\"list\",\"arguments\":\"{}\"}}]}}]}\n\n",
                        "data: {\"choices\":[{\"index\":0,\"delta\":{},\"finish_reason\":\"tool_calls\"}]}\n\n",
                        "data: {\"choices\":[],\"usage\":{\"prompt_tokens\":21,\"completion_tokens\":9,\"prompt_tokens_details\":{\"cached_tokens\":4},\"completion_tokens_details\":{\"reasoning_tokens\":3}}}\n\n",
                        "data: [DONE]\n\n"
                    };
                case "anthropic":
                    return new List<string>
                    {
                        "event: message_start\ndata: {\"type\":\"message_start\",\"message\":{\"id\":\"c1\",\"type\":\"message\",\"model\":\"m-1\",\"content\":[],\"stop_reason\":null,\"usage\":{\"input_tokens\":21,\"output_tokens\":1,\"cache_read_input_tokens\":4,\"cache_creation_input_tokens\":2}}}\n\n",
                        "event: ping\ndata: {\"type\":\"ping\"}\n\n",
                        "event: content_block_start\ndata: {\"type\":\"content_block_start\",\"index\":0,\"content_block\":{\"type\":\"thinking\",\"thinking\":\"\",\"signature\":\"\"}}\n\n",
                        "event: content_block_delta\ndata: {\"type\":\"content_block_delta\",\"index\":0,\"delta\":{\"type\":\"thinking_delta\",\"thinking\":\"think\"}}\n\n",
                        "event: content_block_delta\ndata: {\"type\":\"content_block_delta\",\"index\":0,\"delta\":{\"type\":\"signature_delta\",\"signature\":\"s\"}}\n\n",
                        "event: content_block_start\ndata: {\"type\":\"content_block_start\",\"index\":1,\"content_block\":{\"type\":\"text\",\"text\":\"\"}}\n\n",
                        "event: content_block_delta\ndata: {\"type\":\"content_block_delta\",\"index\":1,\"delta\":{\"type\":\"text_delta\",\"text\":\"Héllo \"}}\n\n",
                        "event: some_new_event\ndata: {\"type\":\"some_new_event\",\"x\":1}\n\n",
                        "event: content_block_delta\ndata: {\"type\":\"content_block_delta\",\"index\":1,\"delta\":{\"type\":\"text_delta\",\"text\":\"世界 🙂\"}}\n\n",
                        "event: content_block_start\ndata: {\"type\":\"content_block_start\",\"index\":2,\"content_block\":{\"type\":\"tool_use\",\"id\":\"t1\",\"name\":\"read\",\"input\":{}}}\n\n",
                        "event: content_block_delta\ndata: {\"type\":\"content_block_delta\",\"index\":2,\"delta\":{\"type\":\"input_json_delta\",\"partial_json\":\"{\\\"path\\\":\"}}\n\n",
                        "event: content_block_delta\ndata: {\"type\":\"content_block_delta\",\"index\":2,\"delta\":{\"type\":\"input_json_delta\",\"partial_json\":\"\\\"a b\\\"}\"}}\n\n",
                        "event: content_block_start\ndata: {\"type\":\"content_block_start\",\"index\":3,\"content_block\":{\"type\":\"tool_use\",\"id\":\"t2\",\"name\":\"list\",\"input\":{}}}\n\n",
                        "event: message_delta\ndata: {\"type\":\"message_delta\",\"delta\":{\"stop_reason\":\"tool_use\",\"stop_sequence\":null},\"usage\":{\"output_tokens\":9}}\n\n",
                        "event: message_stop\ndata: {\"type\":\"message_stop\"}\n\n"
                    };
                default:
                    return new List<string>
                    {
                        "data: {\"candidates\":[{\"content\":{\"role\":\"model\",\"parts\":[{\"text\":\"think\",\"thought\":true}]}}],\"modelVersion\":\"m-1\",\"usageMetadata\":{\"promptTokenCount\":21}}\r\n\r\n",
                        "data: {\"candidates\":[{\"content\":{\"role\":\"model\",\"parts\":[{\"text\":\"Héllo \"}]}}]}\r\n\r\n",
                        "data: {\"candidates\":[{\"content\":{\"role\":\"model\",\"parts\":[{\"text\":\"世界 🙂\"}]}}]}\r\n\r\n",
                        "data: {\"candidates\":[{\"content\":{\"role\":\"model\",\"parts\":[{\"functionCall\":{\"name\":\"read\",\"args\":{\"path\":\"a b\"}}},{\"functionCall\":{\"name\":\"list\",\"args\":{}}}]}}]}\r\n\r\n",
                        "data: {\"candidates\":[{\"finishReason\":\"STOP\"}],\"usageMetadata\":{\"promptTokenCount\":21,\"candidatesTokenCount\":9,\"cachedContentTokenCount\":4,\"thoughtsTokenCount\":3}}\r\n\r\n"
                    };
            }
        }

        internal static ApiSubjectBase Subject(string provider, HttpMessageHandler handler)
        {
            ApiSubjectOptions o = new ApiSubjectOptions { Endpoint = new Uri("http://model.test/v1"), Model = "m", ApiKey = _Secret, Transport = new HandlerTransport(handler) };
            if (provider == "anthropic") return new AnthropicSubject(o);
            return provider == "gemini" ? new GeminiSubject(o) : new OpenAiCompatibleSubject(o);
        }

        private static SubjectRequest Ask(StreamingModeEnum mode)
        {
            return new SubjectRequest { Messages = new List<ChatMessage> { new ChatMessage { Role = MessageRoleEnum.User, Content = "Hi " + _Secret } }, Streaming = mode };
        }

        internal static HttpResponseMessage Sse(IEnumerable<string> events)
        {
            return ScriptedHandler.Reply(200, "text/event-stream", events.Select(e => ScriptedChunk.Text(e)));
        }

        internal static HttpResponseMessage Json(int status, string body)
        {
            return ScriptedHandler.Reply(status, "application/json", new List<ScriptedChunk> { ScriptedChunk.Text(body) });
        }

        private static string Describe(SubjectResponse r)
        {
            return r.Content + "|" + r.Reasoning + "|" + r.FinishReason + "|" + r.ServedModel + "|" + r.MalformedToolCalls + "|" + r.Usage!.InputTokens + "," + r.Usage.OutputTokens + "," + r.Usage.CachedInputTokens + ","
                + r.Usage.CacheWriteTokens + "," + r.Usage.ReasoningTokens + "|" + String.Join(";", r.ToolCalls.Select(c => c.Id + " " + c.Name + " " + c.ArgumentsJson));
        }

        private static async Task<SubjectException> FailsAsync(ApiSubjectBase subject, SubjectRequest request, CancellationToken token)
        {
            try
            {
                await subject.SendAsync(request, token).ConfigureAwait(false);
            }
            catch (SubjectException ex)
            {
                CoreAssert.True(ex.Exchange != null, "the failure has no measurements");
                CoreAssert.True(!ex.Message.Contains(_Secret, StringComparison.Ordinal), "the key is in the message");
                return ex;
            }
            throw new InvalidOperationException("The request did not fail.");
        }

        private static async Task EqualAsync(string provider, CancellationToken token)
        {
            string expected;
            using (ScriptedHandler h = new ScriptedHandler(n => Json(200, Complete(provider))))
            using (ApiSubjectBase s = Subject(provider, h))
            {
                SubjectResponse r = await s.SendAsync(Ask(StreamingModeEnum.Off), token).ConfigureAwait(false);
                expected = Describe(r);
                CoreAssert.True(!r.Exchange!.Streamed && !r.Exchange.StreamRequested && r.Exchange.FirstOutputMs == null, "a complete reply was marked as streamed");
            }
            CoreAssert.True(expected.StartsWith("Héllo 世界 🙂|think|", StringComparison.Ordinal) && expected.Contains("read", StringComparison.Ordinal), "unexpected reply: " + expected);
            if (provider == "gemini") CoreAssert.True(expected.Contains("|21,12,4,,3|", StringComparison.Ordinal), "3 thoughts belong to the output, which Gemini counts apart: " + expected);
            byte[] all = Encoding.UTF8.GetBytes(String.Join("", Events(provider)));
            // One byte at a time splits every line, escape and multi-byte character.
            foreach (int size in new int[] { 1, 2, 3, 7, 64, all.Length })
            {
                List<ScriptedChunk> chunks = all.Chunk(size).Select(c => new ScriptedChunk(c)).ToList();
                using (ScriptedHandler h = new ScriptedHandler(n => ScriptedHandler.Reply(200, "text/event-stream; charset=utf-8", chunks)))
                using (ApiSubjectBase s = Subject(provider, h))
                {
                    SubjectResponse r = await s.SendAsync(Ask(StreamingModeEnum.On), token).ConfigureAwait(false);
                    CoreAssert.Equal(expected, Describe(r), provider + " in chunks of " + size);
                    CoreAssert.True(r.Exchange!.Streamed && r.Exchange.FirstReasoningMs != null && r.Exchange.FirstTextMs != null && r.Exchange.FirstToolCallMs != null, "missing first output times");
                    CoreAssert.Equal((long)all.Length, r.Exchange.ResponseBytes, "response bytes");
                    CoreAssert.Equal(1, h.Bodies.Count, "requests");
                }
            }
        }

        private static async Task CutShortAsync(string provider, CancellationToken token)
        {
            List<string> events = Events(provider);
            // Everything up to, but not including, the event that completes the response.
            int end = events.FindIndex(e => e.Contains("finish_reason\":\"tool", StringComparison.Ordinal) || e.Contains("finishReason", StringComparison.Ordinal) || e.Contains("\"message_stop\"", StringComparison.Ordinal));
            foreach (int keep in new int[] { 0, 3, end })
            {
                using (ScriptedHandler h = new ScriptedHandler(n => Sse(events.Take(keep))))
                using (ApiSubjectBase s = Subject(provider, h))
                {
                    SubjectException ex = await FailsAsync(s, Ask(StreamingModeEnum.On), token).ConfigureAwait(false);
                    CoreAssert.Equal(SubjectFailureEnum.StreamIncomplete, ex.Failure, "failure after " + keep + " events");
                    CoreAssert.True(ex.IsTransient, "not transient");
                }
            }
        }

        private static async Task BreakAsync(string provider, CancellationToken token)
        {
            List<ScriptedChunk> chunks = Events(provider).Take(4).Select(e => ScriptedChunk.Text(e)).ToList();
            chunks.Add(new ScriptedChunk(Array.Empty<byte>(), 0, true));
            using (ScriptedHandler h = new ScriptedHandler(n => ScriptedHandler.Reply(200, "text/event-stream", chunks)))
            using (ApiSubjectBase s = Subject(provider, h))
            {
                SubjectException ex = await FailsAsync(s, Ask(StreamingModeEnum.On), token).ConfigureAwait(false);
                CoreAssert.Equal(SubjectFailureEnum.Connection, ex.Failure, "failure");
                CoreAssert.True(ex.IsTransient && ex.Exchange!.OutputParts > 0 && ex.Exchange.ResponseBytes > 0, "the partial stream was not measured");
            }
        }

        private static async Task FallbackAsync(string provider, CancellationToken token)
        {
            string refusal = "{\"error\":{\"message\":\"streaming is not supported\"}}";
            using (ScriptedHandler h = new ScriptedHandler(n => n == 0 ? Json(400, refusal) : Json(200, Complete(provider))))
            using (ApiSubjectBase s = Subject(provider, h))
            {
                SubjectResponse first = await s.SendAsync(Ask(StreamingModeEnum.Auto), token).ConfigureAwait(false);
                CoreAssert.True(first.Exchange!.StreamRefused && !first.Exchange.Streamed, "the refusal was not recorded");
                SubjectResponse second = await s.SendAsync(Ask(StreamingModeEnum.Auto), token).ConfigureAwait(false);
                CoreAssert.True(!second.Exchange!.StreamRequested, "streaming was asked for again");
                CoreAssert.Equal(3, h.Bodies.Count, "requests");
            }
            using (ScriptedHandler h = new ScriptedHandler(n => Json(400, refusal)))
            using (ApiSubjectBase s = Subject(provider, h))
            {
                CoreAssert.Equal(SubjectFailureEnum.HttpStatus, (await FailsAsync(s, Ask(StreamingModeEnum.On), token).ConfigureAwait(false)).Failure, "On");
                CoreAssert.Equal(1, h.Bodies.Count, "On was repeated");
            }
            using (ScriptedHandler h = new ScriptedHandler(n => Json(400, "{\"error\":{\"message\":\"context too long\"}}")))
            using (ApiSubjectBase s = Subject(provider, h))
            {
                await FailsAsync(s, Ask(StreamingModeEnum.Auto), token).ConfigureAwait(false);
                CoreAssert.Equal(1, h.Bodies.Count, "an unrelated error was repeated");
            }
        }

        private static async Task CaptureAsync(string provider, CancellationToken token)
        {
            foreach (StreamingModeEnum mode in new StreamingModeEnum[] { StreamingModeEnum.Off, StreamingModeEnum.On })
            {
                using (ScriptedHandler h = new ScriptedHandler(n => mode == StreamingModeEnum.On ? Sse(Events(provider)) : Json(200, Complete(provider))))
                using (ApiSubjectBase s = Subject(provider, h))
                {
                    SubjectRequest r = Ask(mode);
                    SubjectExchange without = (await s.SendAsync(r, token).ConfigureAwait(false)).Exchange!;
                    CoreAssert.True(without.RequestBody == null && without.ResponseBody == null && without.Parts == null, "bodies were kept without asking");
                    r.CaptureContent = true;
                    SubjectExchange with = (await s.SendAsync(r, token).ConfigureAwait(false)).Exchange!;
                    CoreAssert.True(with.RequestBody!.Contains("Hi ***", StringComparison.Ordinal) && !with.RequestBody.Contains(_Secret, StringComparison.Ordinal), "request body: " + with.RequestBody);
                    CoreAssert.True(with.ResponseBody!.Contains("m-1", StringComparison.Ordinal), "response body: " + with.ResponseBody);
                    CoreAssert.True((mode == StreamingModeEnum.On) == (with.Parts?.Count > 0), "parts");
                }
            }
        }

        private static async Task StreamErrorsAsync(CancellationToken token)
        {
            await StreamErrorAsync("anthropic", "event: error\ndata: {\"type\":\"error\",\"error\":{\"type\":\"overloaded_error\",\"message\":\"Overloaded\"}}\n\n", 529, true, token).ConfigureAwait(false);
            await StreamErrorAsync("anthropic", "event: error\ndata: {\"type\":\"error\",\"error\":{\"type\":\"invalid_request_error\",\"message\":\"no\"}}\n\n", 400, false, token).ConfigureAwait(false);
            await StreamErrorAsync("openai", "data: {\"error\":{\"type\":\"rate_limit_exceeded\",\"message\":\"slow down " + _Secret + "\"}}\n\n", 429, true, token).ConfigureAwait(false);
            await StreamErrorAsync("openai", "data: {\"error\":{\"code\":502,\"message\":\"upstream\"}}\n\n", 502, true, token).ConfigureAwait(false);
            await StreamErrorAsync("openai", "data: {\"error\":\"model crashed\"}\n\n", null, true, token).ConfigureAwait(false);
            await StreamErrorAsync("gemini", "data: {\"error\":{\"code\":403,\"status\":\"PERMISSION_DENIED\",\"message\":\"no\"}}\n\n", 403, false, token).ConfigureAwait(false);
        }

        private static async Task StreamErrorAsync(string provider, string data, int? status, bool transient, CancellationToken token)
        {
            using (ScriptedHandler h = new ScriptedHandler(n => Sse(Events(provider).Take(2).Append(data))))
            using (ApiSubjectBase s = Subject(provider, h))
            {
                SubjectException ex = await FailsAsync(s, Ask(StreamingModeEnum.Auto), token).ConfigureAwait(false);
                CoreAssert.Equal(SubjectFailureEnum.StreamError, ex.Failure, data);
                CoreAssert.Equal(status, ex.StatusCode, data);
                CoreAssert.Equal(transient, ex.IsTransient, data);
            }
        }

        private static string Call(string call)
        {
            return "data: {\"choices\":[{\"index\":0,\"delta\":{\"tool_calls\":[" + call + "]}}]}\n\n";
        }

        private static async Task ToolCallNumberingAsync(CancellationToken token)
        {
            string end = "data: {\"choices\":[{\"index\":0,\"delta\":{},\"finish_reason\":\"tool_calls\"}],\"usage\":{\"prompt_tokens\":-4,\"completion_tokens\":1}}\n\n";
            List<string[]> variants = new List<string[]>
            {
                // No index at all, then the same index reused for a second id.
                new string[] { Call("{\"id\":\"a\",\"function\":{\"name\":\"x\",\"arguments\":\"{\\\"n\\\":\"}}"), Call("{\"function\":{\"arguments\":\"1}\"}}"), Call("{\"id\":\"b\",\"function\":{\"name\":\"y\",\"arguments\":\"{}\"}}") },
                new string[] { Call("{\"index\":0,\"id\":\"a\",\"function\":{\"name\":\"x\",\"arguments\":\"{\\\"n\\\":1}\"}}"), Call("{\"index\":0,\"id\":\"b\",\"function\":{\"name\":\"y\",\"arguments\":\"{}\"}}") },
                new string[] { Call("{\"index\":0,\"id\":\"a\",\"function\":{\"name\":\"x\",\"arguments\":\"{\\\"n\\\"\"}},{\"index\":1,\"id\":\"b\",\"function\":{\"name\":\"y\",\"arguments\":\"{\"}}"), Call("{\"index\":0,\"id\":\"\",\"function\":{\"arguments\":\":1}\"}},{\"index\":1,\"id\":\"b\",\"function\":{\"arguments\":\"}\"}}") }
            };
            for (int i = 0; i < variants.Count; i++)
            {
                using (ScriptedHandler h = new ScriptedHandler(n => Sse(variants[i].Append(end))))
                using (ApiSubjectBase s = Subject("openai", h))
                {
                    SubjectResponse r = await s.SendAsync(Ask(StreamingModeEnum.On), token).ConfigureAwait(false);
                    CoreAssert.Equal("a x {\"n\":1};b y {}", String.Join(";", r.ToolCalls.Select(c => c.Id + " " + c.Name + " " + c.ArgumentsJson)), "variant " + i);
                    CoreAssert.Equal(0L, r.Usage!.InputTokens, "a negative count from the provider");
                }
            }
        }

        private static async Task BadToolArgumentsAsync(CancellationToken token)
        {
            foreach (string provider in new string[] { "openai", "anthropic" })
            {
                List<string> events = Events(provider).Where(e => !e.Contains("a b", StringComparison.Ordinal)).ToList();
                using (ScriptedHandler h = new ScriptedHandler(n => Sse(events)))
                using (ApiSubjectBase s = Subject(provider, h))
                {
                    SubjectResponse r = await s.SendAsync(Ask(StreamingModeEnum.On), token).ConfigureAwait(false);
                    CoreAssert.Equal(1, r.MalformedToolCalls, provider);
                    CoreAssert.Equal(2, r.ToolCalls.Count, provider + " calls");
                }
            }
        }

        private static async Task IgnoredStreamAsync(CancellationToken token)
        {
            using (ScriptedHandler h = new ScriptedHandler(n => Json(200, Complete("openai"))))
            using (ApiSubjectBase s = Subject("openai", h))
            {
                SubjectResponse r = await s.SendAsync(Ask(StreamingModeEnum.On), token).ConfigureAwait(false);
                CoreAssert.True(r.Exchange!.StreamRequested && !r.Exchange.Streamed && r.Exchange.FirstOutputMs == null, "wrong stream flags");
                CoreAssert.True(h.Bodies[0].Contains("\"include_usage\":true", StringComparison.Ordinal), "usage was not asked for");
            }
        }

        private static async Task TimeoutAsync(SubjectFailureEnum expected, CancellationToken token)
        {
            List<string> events = Events("anthropic");
            List<ScriptedChunk> chunks = new List<ScriptedChunk> { ScriptedChunk.Text(events[0]) };
            if (expected == SubjectFailureEnum.FirstOutputTimeout) for (int i = 0; i < 20; i++) chunks.Add(ScriptedChunk.Text(events[1], 100));
            else chunks.AddRange(events.Skip(2).Take(2).Select(e => ScriptedChunk.Text(e)));
            chunks.Add(new ScriptedChunk(Array.Empty<byte>(), -1));
            using (ScriptedHandler h = new ScriptedHandler(n => ScriptedHandler.Reply(200, "text/event-stream", chunks)))
            using (ApiSubjectBase s = Subject("anthropic", h))
            {
                SubjectRequest r = Ask(StreamingModeEnum.On);
                r.AttemptTimeoutSeconds = expected == SubjectFailureEnum.Timeout ? 1 : 60;
                r.FirstOutputTimeoutSeconds = expected == SubjectFailureEnum.FirstOutputTimeout ? 1 : 60;
                r.IdleTimeoutSeconds = expected == SubjectFailureEnum.IdleTimeout ? 1 : 60;
                SubjectException ex = await FailsAsync(s, r, token).ConfigureAwait(false);
                CoreAssert.Equal(expected, ex.Failure, "failure");
                CoreAssert.True(ex.IsTransient && ex.Exchange!.TotalMs >= 900 && ex.Exchange.TotalMs < 10000, "total was " + ex.Exchange!.TotalMs);
            }
        }

        private static async Task CallerCancelAsync(CancellationToken token)
        {
            using (ScriptedHandler h = new ScriptedHandler(n => ScriptedHandler.Reply(200, "text/event-stream", new List<ScriptedChunk> { new ScriptedChunk(Array.Empty<byte>(), -1) })))
            using (ApiSubjectBase s = Subject("openai", h))
            using (CancellationTokenSource cts = CancellationTokenSource.CreateLinkedTokenSource(token))
            {
                cts.CancelAfter(50);
                bool canceled = false;
                try
                {
                    await s.SendAsync(Ask(StreamingModeEnum.On), cts.Token).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    canceled = true;
                }
                CoreAssert.True(canceled, "not canceled");
            }
        }

        private static async Task TimingAsync(CancellationToken token)
        {
            List<string> e = Events("gemini");
            List<ScriptedChunk> chunks = new List<ScriptedChunk> { ScriptedChunk.Text(e[0], 200), ScriptedChunk.Text(e[1], 50), ScriptedChunk.Text(e[2], 300), ScriptedChunk.Text(e[3], 50), ScriptedChunk.Text(e[4], 100) };
            using (ScriptedHandler h = new ScriptedHandler(n => ScriptedHandler.Reply(200, "text/event-stream", chunks)))
            using (ApiSubjectBase s = Subject("gemini", h))
            {
                SubjectExchange x = (await s.SendAsync(Ask(StreamingModeEnum.On), token).ConfigureAwait(false)).Exchange!;
                // Lower bounds are exact; upper bounds are loose, because a busy machine only ever adds time.
                CoreAssert.True(x.FirstReasoningMs >= 195 && x.FirstReasoningMs == x.FirstOutputMs, "first reasoning " + x.FirstReasoningMs);
                CoreAssert.True(x.FirstTextMs - x.FirstReasoningMs >= 45, "first text " + x.FirstTextMs);
                CoreAssert.True(x.GapMaxMs >= 295 && x.GapMaxMs < 3000, "longest gap " + x.GapMaxMs);
                CoreAssert.True(x.GapMedianMs >= 45 && x.GapMedianMs <= x.GapP95Ms && x.GapP95Ms <= x.GapMaxMs, "gap order");
                CoreAssert.Equal(4, x.OutputParts, "parts");
                CoreAssert.True(x.HeadersMs <= x.FirstByteMs && x.FirstByteMs <= x.FirstOutputMs && x.FirstOutputMs <= x.LastOutputMs && x.LastOutputMs + 95 <= x.TotalMs, "times out of order");
                CoreAssert.True(h.Urls[0].EndsWith(":streamGenerateContent?alt=sse", StringComparison.Ordinal), h.Urls[0]);
            }
        }

        private static async Task HandlerOwnershipAsync(CancellationToken token)
        {
            using (ScriptedHandler h = new ScriptedHandler(n => Json(200, Complete("openai"))))
            {
                for (int i = 0; i < 2; i++)
                {
                    using (ApiSubjectBase s = Subject("openai", h)) await s.SendAsync(Ask(StreamingModeEnum.Off), token).ConfigureAwait(false);
                    CoreAssert.True(!h.Disposed, "the host's handler was disposed");
                }
                CoreAssert.Equal(2, h.Bodies.Count, "requests through the host's handler");
            }
        }
    }
}
