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
    using Waffle.Subjects;

    /// <summary>
    /// Subject reached through the OpenAI Chat Completions wire format (OpenAI, Ollama, vLLM, LM Studio, llama.cpp server, OpenRouter, Azure).
    /// Responses are not streamed. Thread safe.
    /// </summary>
    public class OpenAiCompatibleSubject : ApiSubjectBase
    {
        private static readonly HttpClient _ProbeHttp = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };

        /// <summary>
        /// Instantiate the subject.
        /// </summary>
        /// <param name="options">Options. Not null.</param>
        /// <exception cref="ArgumentNullException">Options is null.</exception>
        /// <exception cref="Waffle.Exceptions.WaffleConfigurationException">Options are invalid.</exception>
        public OpenAiCompatibleSubject(ApiSubjectOptions options)
            : base(options, "openai", new Uri("https://api.openai.com/v1"), AuthModeEnum.Bearer, null)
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
            body["stream"] = false;
            return body.ToJsonString();
        }

        /// <inheritdoc />
        public override async Task<SubjectResponse> SendAsync(SubjectRequest request, CancellationToken token)
        {
            ValidateRequest(request);
            string body = BuildBody(request);
            using (JsonDocument doc = await PostJsonAsync(BaseUrl + "/chat/completions", body, null, token).ConfigureAwait(false))
            {
                return Parse(doc.RootElement);
            }
        }

        /// <summary>
        /// Ask the server for the model's context window. Tries the Ollama /api/show endpoint on the endpoint's host.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Context window in tokens, or null when it cannot be found.</returns>
        public async Task<int?> DetectContextWindowAsync(CancellationToken token)
        {
            try
            {
                Uri baseUri = new Uri(BaseUrl);
                string showUrl = baseUri.GetLeftPart(UriPartial.Authority) + "/api/show";
                JsonObject req = new JsonObject();
                req["model"] = Options.Model;
                using (StringContent content = new StringContent(req.ToJsonString(), new UTF8Encoding(false), "application/json"))
                using (HttpResponseMessage resp = await _ProbeHttp.PostAsync(showUrl, content, token).ConfigureAwait(false))
                {
                    if (!resp.IsSuccessStatusCode) return null;
                    string text = await resp.Content.ReadAsStringAsync(token).ConfigureAwait(false);
                    using (JsonDocument doc = JsonDocument.Parse(text))
                    {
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

        private SubjectResponse Parse(JsonElement root)
        {
            SubjectResponse ret = new SubjectResponse();
            ret.ServedModel = ApiJson.GetString(root, "model");
            JsonElement usage = ApiJson.Get(root, "usage");
            if (usage.ValueKind == JsonValueKind.Object)
                ret.Usage = new TokenUsage { InputTokens = ApiJson.GetLong(usage, "prompt_tokens"), OutputTokens = ApiJson.GetLong(usage, "completion_tokens") };

            JsonElement choices = ApiJson.Get(root, "choices");
            if (choices.ValueKind != JsonValueKind.Array || choices.GetArrayLength() < 1)
                throw new Waffle.Exceptions.SubjectException("openai response has no choices.", null, false);
            JsonElement choice = choices[0];
            ret.FinishReason = ApiJson.GetString(choice, "finish_reason");
            JsonElement message = ApiJson.Get(choice, "message");
            ret.Content = ApiJson.GetString(message, "content") ?? "";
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
            return ret;
        }
    }
}
