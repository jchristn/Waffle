namespace Waffle.Subjects.Api
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Net.Http;
    using System.Text;
    using System.Text.Json;
    using System.Text.Json.Nodes;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Cases;
    using Waffle.Performance;
    using Waffle.Subjects;
    using Waffle.Subjects.Api.Streaming;

    /// <summary>
    /// Subject reached through the OpenAI Chat Completions wire format (OpenAI, Ollama, vLLM, LM Studio, llama.cpp server, OpenRouter, Azure).
    /// Thread safe.
    /// </summary>
    public class OpenAiCompatibleSubject : ApiSubjectBase, IContextWindowSource
    {
        /// <summary>
        /// Instantiate the subject.
        /// </summary>
        /// <param name="options">Options. Not null.</param>
        /// <exception cref="ArgumentNullException">Options is null.</exception>
        /// <exception cref="Waffle.Exceptions.WaffleConfigurationException">Options are invalid.</exception>
        public OpenAiCompatibleSubject(ApiSubjectOptions options)
            : this(options, ApiProviderNames.OpenAi, new Uri("https://api.openai.com/v1"), null)
        {
        }

        /// <summary>
        /// Instantiate a subject of another provider with the same wire format.
        /// </summary>
        private protected OpenAiCompatibleSubject(ApiSubjectOptions options, string provider, Uri defaultEndpoint, Func<Uri, Uri>? complete)
            : base(options, provider, defaultEndpoint, AuthModeEnum.Bearer, null, complete)
        {
        }

        /// <summary>
        /// Build the JSON request body for a request. Exposed for tests and diagnostics.
        /// </summary>
        /// <param name="request">Request. Not null.</param>
        /// <returns>JSON body.</returns>
        /// <exception cref="ArgumentNullException">Request is null.</exception>
        public string BuildBody(SubjectRequest request)
        {
            return BuildBody(request, false);
        }

        /// <summary>
        /// Build the JSON request body for a request.
        /// </summary>
        /// <param name="request">Request. Not null.</param>
        /// <param name="stream">Whether to ask for a streamed response.</param>
        /// <returns>JSON body.</returns>
        /// <exception cref="ArgumentNullException">Request is null.</exception>
        public virtual string BuildBody(SubjectRequest request, bool stream)
        {
            ValidateRequest(request);
            JsonObject body = new JsonObject();
            body["model"] = Options.Model;
            JsonArray messages = new JsonArray();
            if (!String.IsNullOrEmpty(request.System))
            {
                JsonObject sys = new JsonObject();
                sys["role"] = "system";
                sys["content"] = request.System;
                messages.Add((JsonNode)sys);
            }
            foreach (ChatMessage m in request.Messages)
            {
                if (m.Role == MessageRoleEnum.System)
                {
                    JsonObject sys = new JsonObject();
                    sys["role"] = "system";
                    sys["content"] = m.Content;
                    messages.Add((JsonNode)sys);
                }
                else if (m.Role == MessageRoleEnum.User)
                {
                    JsonObject u = new JsonObject();
                    u["role"] = "user";
                    u["content"] = m.Content;
                    messages.Add((JsonNode)u);
                }
                else if (m.Role == MessageRoleEnum.Assistant)
                {
                    JsonObject a = new JsonObject();
                    a["role"] = "assistant";
                    bool hasCalls = m.ToolCalls != null && m.ToolCalls.Count > 0;
                    if (hasCalls && String.IsNullOrEmpty(m.Content)) a["content"] = null;
                    else a["content"] = m.Content;
                    if (hasCalls)
                    {
                        JsonArray calls = new JsonArray();
                        foreach (ToolCall tc in m.ToolCalls!)
                        {
                            JsonObject fn = new JsonObject();
                            fn["name"] = tc.Name;
                            fn["arguments"] = String.IsNullOrEmpty(tc.ArgumentsJson) ? "{}" : tc.ArgumentsJson;
                            JsonObject call = new JsonObject();
                            call["id"] = tc.Id;
                            call["type"] = "function";
                            call["function"] = fn;
                            calls.Add((JsonNode)call);
                        }
                        a["tool_calls"] = calls;
                        OpenAiReasoning.Restore(m.ProviderContent, a);
                    }
                    messages.Add((JsonNode)a);
                }
                else
                {
                    JsonObject t = new JsonObject();
                    t["role"] = "tool";
                    t["tool_call_id"] = m.ToolCallId ?? "";
                    if (!String.IsNullOrEmpty(m.Name)) t["name"] = m.Name;
                    t["content"] = m.Content;
                    messages.Add((JsonNode)t);
                }
            }
            body["messages"] = messages;

            if (Options.EnableTools && request.Tools != null && request.Tools.Count > 0)
            {
                JsonArray tools = new JsonArray();
                foreach (ToolDefinition def in request.Tools)
                {
                    JsonObject fn = new JsonObject();
                    fn["name"] = def.Name;
                    fn["description"] = def.Description;
                    fn["parameters"] = ApiJson.Schema(def.ParametersSchemaJson);
                    JsonObject tool = new JsonObject();
                    tool["type"] = "function";
                    tool["function"] = fn;
                    tools.Add((JsonNode)tool);
                }
                body["tools"] = tools;
            }

            SamplingSettings s = request.Sampling ?? new SamplingSettings();
            if (s.Temperature != null) body["temperature"] = s.Temperature.Value;
            if (s.TopP != null) body["top_p"] = s.TopP.Value;
            if (s.MaxTokens != null) body["max_tokens"] = s.MaxTokens.Value;
            if (s.Seed != null) body["seed"] = s.Seed.Value;
            if (!String.IsNullOrEmpty(s.ReasoningEffort)) body["reasoning_effort"] = s.ReasoningEffort;
            body["stream"] = stream;
            if (stream)
            {
                // Without this the usage of a streamed response is not reported.
                JsonObject options = new JsonObject();
                options["include_usage"] = true;
                body["stream_options"] = options;
            }
            return body.ToJsonString();
        }

        /// <summary>
        /// The call that sends a body to the model.
        /// </summary>
        private protected virtual ApiCall ChatCall(string body)
        {
            return new ApiCall { Url = BaseUrl + "/chat/completions", Body = body };
        }

        /// <summary>
        /// An assembler for one streamed response.
        /// </summary>
        private protected virtual IStreamAssembler Assembler()
        {
            return new OpenAiStreamAssembler();
        }

        /// <inheritdoc />
        public override async Task<SubjectResponse> SendAsync(SubjectRequest request, CancellationToken token)
        {
            ValidateRequest(request);
            try
            {
                using (ApiExchange exchange = await ModelCallAsync(request, stream => ChatCall(BuildBody(request, stream)), Assembler, token).ConfigureAwait(false))
                {
                    return Read(exchange, Parse);
                }
            }
            catch (Waffle.Exceptions.SubjectException ex)
            {
                SubjectResponse? answer = AnswerFrom(ex);
                if (answer == null) throw;
                answer.Exchange = ex.Exchange;
                return answer;
            }
        }

        /// <summary>
        /// The answer to use when a server reports as an error what the model itself did wrong. Such a request is not sent again, and the
        /// answer is graded like any other. The base class knows no such errors.
        /// </summary>
        /// <param name="failure">Failure of the request. Not null.</param>
        /// <returns>Answer, or null when the failure is one of the server or the connection.</returns>
        /// <exception cref="ArgumentNullException">Failure is null.</exception>
        protected virtual SubjectResponse? AnswerFrom(Waffle.Exceptions.SubjectException failure)
        {
            ArgumentNullException.ThrowIfNull(failure);
            return null;
        }

        /// <summary>
        /// Ask the server for the model's context window. Tries the Ollama /api/show endpoint on the endpoint's host, or below its path
        /// when the subject uses Ollama's own API.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Context window in tokens, or null when it cannot be found.</returns>
        public async Task<int?> DetectContextWindowAsync(CancellationToken token)
        {
            try
            {
                JsonObject req = new JsonObject();
                req["model"] = Options.Model;
                using (CancellationTokenSource timeout = CancellationTokenSource.CreateLinkedTokenSource(token))
                {
                    timeout.CancelAfter(TimeSpan.FromSeconds(10));
                    using (JsonDocument? doc = await ShowAsync(req.ToJsonString(), timeout.Token).ConfigureAwait(false))
                    {
                        if (doc == null) return null;
                        JsonElement info = ApiJson.Get(doc.RootElement, "model_info");
                        if (info.ValueKind == JsonValueKind.Object)
                        {
                            foreach (JsonProperty p in info.EnumerateObject())
                            {
                                int v;
                                if (p.Name.EndsWith(".context_length", StringComparison.Ordinal) && p.Value.ValueKind == JsonValueKind.Number && p.Value.TryGetInt32(out v))
                                    return v;
                            }
                        }
                        string? parameters = ApiJson.GetString(doc.RootElement, "parameters");
                        if (parameters != null)
                        {
                            foreach (string line in parameters.Split('\n'))
                            {
                                string[] parts = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
                                int v;
                                if (parts.Length == 2 && parts[0] == "num_ctx" && Int32.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out v)) return v;
                            }
                        }
                    }
                }
                return null;
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception)
            {
                return null;
            }
        }

        /// <summary>
        /// Ask Ollama to describe the model, for DetectContextWindowAsync. Null when it refuses.
        /// </summary>
        private protected virtual async Task<JsonDocument?> ShowAsync(string body, CancellationToken token)
        {
            // No key is sent, as in 0.1.0.
            using (StringContent content = new StringContent(body, new UTF8Encoding(false), "application/json"))
            using (HttpResponseMessage resp = await Http.PostAsync(new Uri(BaseUrl).GetLeftPart(UriPartial.Authority) + "/api/show", content, token).ConfigureAwait(false))
                return resp.IsSuccessStatusCode ? JsonText.Parse(await resp.Content.ReadAsStringAsync(token).ConfigureAwait(false)) : null;
        }

        /// <summary>
        /// Ask the server for every context size it reports for the model: the model list, then the routes of Ollama,
        /// llama.cpp, LM Studio and text-generation-inference on the endpoint's host. Unlike DetectContextWindowAsync it
        /// tells the limit in effect from the most the model supports. No tokens are used.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Report. Without findings it carries a reason.</returns>
        /// <exception cref="OperationCanceledException">Canceled.</exception>
        public Task<ContextWindowReport> DiscoverContextWindowAsync(CancellationToken token)
        {
            return WindowAsync(false, token);
        }

        /// <inheritdoc />
        public Task<ContextWindowReport> LoadContextWindowAsync(CancellationToken token)
        {
            return WindowAsync(true, token);
        }

        private Task<ContextWindowReport> WindowAsync(bool load, CancellationToken token)
        {
            return Discovery((url, body, t) => body == null ? GetJsonAsync(url.AbsoluteUri, null, t) : PostJsonAsync(url.AbsoluteUri, body, null, t)).RunAsync(load, token);
        }

        /// <summary>
        /// The search for the context window, at the addresses that this API has.
        /// </summary>
        private protected virtual ContextWindowDiscovery Discovery(Func<Uri, string?, CancellationToken, Task<JsonDocument>> fetch)
        {
            return new ContextWindowDiscovery(new Uri(BaseUrl), Options.Model, fetch);
        }

        /// <summary>
        /// Read a complete response.
        /// </summary>
        private protected virtual SubjectResponse Parse(JsonElement root)
        {
            SubjectResponse ret = new SubjectResponse();
            ret.ServedModel = ApiJson.GetString(root, "model");
            JsonElement usage = ApiJson.Get(root, "usage");
            if (usage.ValueKind == JsonValueKind.Object)
                ret.Usage = new TokenUsage
                {
                    InputTokens = ApiJson.GetLong(usage, "prompt_tokens"),
                    OutputTokens = ApiJson.GetLong(usage, "completion_tokens"),
                    CachedInputTokens = ApiJson.GetLongOrNull(ApiJson.Get(usage, "prompt_tokens_details"), "cached_tokens"),
                    ReasoningTokens = ApiJson.GetLongOrNull(ApiJson.Get(usage, "completion_tokens_details"), "reasoning_tokens")
                };

            JsonElement choices = ApiJson.Get(root, "choices");
            if (choices.ValueKind != JsonValueKind.Array || choices.GetArrayLength() < 1)
                throw new Waffle.Exceptions.SubjectException(Info.Provider + " response has no choices.", null, false);
            JsonElement choice = choices[0];
            ret.FinishReason = ApiJson.GetString(choice, "finish_reason");
            JsonElement message = ApiJson.Get(choice, "message");
            ret.Content = ApiJson.GetString(message, "content") ?? "";
            string? reasoning = OpenAiReasoning.Field(message);
            ret.Reasoning = reasoning == null ? null : ApiJson.GetString(message, reasoning);
            ReadCalls(message, ret);
            if (ret.ToolCalls.Count > 0) ret.ProviderContent = OpenAiReasoning.Keep(message);
            return ret;
        }

        /// <summary>
        /// Read the tool calls of a message. Arguments may be text or an object, and a call without an id gets one.
        /// </summary>
        private protected static void ReadCalls(JsonElement message, SubjectResponse ret)
        {
            JsonElement calls = ApiJson.Get(message, "tool_calls");
            if (calls.ValueKind == JsonValueKind.Array)
            {
                int i = 0;
                foreach (JsonElement call in calls.EnumerateArray())
                {
                    JsonElement fn = ApiJson.Get(call, "function");
                    string name = ApiJson.GetString(fn, "name") ?? "";
                    JsonElement argsEl = ApiJson.Get(fn, "arguments");
                    string args;
                    if (argsEl.ValueKind == JsonValueKind.String) args = argsEl.GetString() ?? "";
                    else if (argsEl.ValueKind == JsonValueKind.Object) args = argsEl.GetRawText();
                    else args = "";
                    if (String.IsNullOrWhiteSpace(args)) args = "{}";
                    if (!ApiJson.IsObject(args) || String.IsNullOrEmpty(name)) ret.MalformedToolCalls++;
                    string id = ApiJson.GetString(call, "id") ?? ("call_" + i.ToString(CultureInfo.InvariantCulture));
                    ret.ToolCalls.Add(new ToolCall { Id = id, Name = name, ArgumentsJson = args });
                    i++;
                }
            }
        }
    }
}
