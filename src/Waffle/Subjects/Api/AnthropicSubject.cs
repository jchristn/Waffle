namespace Waffle.Subjects.Api
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Text.Json;
    using System.Text.Json.Nodes;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Cases;
    using Waffle.Exceptions;
    using Waffle.Subjects;
    using Waffle.Subjects.Api.Streaming;

    /// <summary>
    /// Subject reached through the Anthropic Messages wire format. Tool results are sent as tool_result blocks in a
    /// user message; a reasoning effort enables extended thinking with a token budget (low 1024, medium 4096,
    /// high 16000). Thread safe.
    /// </summary>
    public class AnthropicSubject : ApiSubjectBase
    {
        /// <summary>
        /// Instantiate the subject.
        /// </summary>
        /// <param name="options">Options. Not null.</param>
        /// <exception cref="ArgumentNullException">Options is null.</exception>
        /// <exception cref="WaffleConfigurationException">Options are invalid.</exception>
        public AnthropicSubject(ApiSubjectOptions options)
            : base(options, "anthropic", new Uri("https://api.anthropic.com/v1"), AuthModeEnum.Header, "x-api-key")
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
        public string BuildBody(SubjectRequest request, bool stream)
        {
            ValidateRequest(request);
            SamplingSettings s = request.Sampling ?? new SamplingSettings();
            JsonObject body = new JsonObject();
            body["model"] = Options.Model;

            int budget = ThinkingBudget(s.ReasoningEffort);
            int maxTokens = s.MaxTokens ?? Options.DefaultMaxTokens;
            if (budget > 0 && maxTokens <= budget) maxTokens = budget + Options.DefaultMaxTokens;
            body["max_tokens"] = maxTokens;

            List<string> systemParts = new List<string>();
            if (!String.IsNullOrEmpty(request.System)) systemParts.Add(request.System);
            foreach (ChatMessage m in request.Messages)
                if (m.Role == MessageRoleEnum.System && !String.IsNullOrEmpty(m.Content)) systemParts.Add(m.Content);
            if (systemParts.Count > 0) body["system"] = String.Join("\n\n", systemParts);

            JsonArray messages = new JsonArray();
            JsonObject? current = null;
            string? currentRole = null;
            foreach (ChatMessage m in request.Messages)
            {
                if (m.Role == MessageRoleEnum.System) continue;
                string role = m.Role == MessageRoleEnum.Assistant ? "assistant" : "user";
                if (current == null || currentRole != role)
                {
                    current = new JsonObject();
                    current["role"] = role;
                    current["content"] = new JsonArray();
                    messages.Add((JsonNode)current);
                    currentRole = role;
                }
                JsonArray blocks = (JsonArray)current["content"]!;
                if (m.Role == MessageRoleEnum.Tool)
                {
                    JsonObject tr = new JsonObject();
                    tr["type"] = "tool_result";
                    tr["tool_use_id"] = m.ToolCallId ?? "";
                    tr["content"] = m.Content;
                    blocks.Add((JsonNode)tr);
                }
                else
                {
                    if (!String.IsNullOrEmpty(m.Content))
                    {
                        JsonObject text = new JsonObject();
                        text["type"] = "text";
                        text["text"] = m.Content;
                        blocks.Add((JsonNode)text);
                    }
                    if (m.Role == MessageRoleEnum.Assistant && m.ToolCalls != null)
                    {
                        foreach (ToolCall tc in m.ToolCalls)
                        {
                            JsonObject use = new JsonObject();
                            use["type"] = "tool_use";
                            use["id"] = tc.Id;
                            use["name"] = tc.Name;
                            use["input"] = ApiJson.ObjectOrEmpty(tc.ArgumentsJson);
                            blocks.Add((JsonNode)use);
                        }
                    }
                    if (blocks.Count == 0)
                    {
                        JsonObject empty = new JsonObject();
                        empty["type"] = "text";
                        empty["text"] = " ";
                        blocks.Add((JsonNode)empty);
                    }
                }
            }
            body["messages"] = messages;

            if (Options.EnableTools && request.Tools != null && request.Tools.Count > 0)
            {
                JsonArray tools = new JsonArray();
                foreach (ToolDefinition def in request.Tools)
                {
                    JsonObject tool = new JsonObject();
                    tool["name"] = def.Name;
                    tool["description"] = def.Description;
                    tool["input_schema"] = ApiJson.Schema(def.ParametersSchemaJson);
                    tools.Add((JsonNode)tool);
                }
                body["tools"] = tools;
            }

            if (budget > 0)
            {
                JsonObject thinking = new JsonObject();
                thinking["type"] = "enabled";
                thinking["budget_tokens"] = budget;
                body["thinking"] = thinking;
            }
            else
            {
                if (s.Temperature != null) body["temperature"] = s.Temperature.Value;
                if (s.TopP != null) body["top_p"] = s.TopP.Value;
            }
            if (stream) body["stream"] = true;
            return body.ToJsonString();
        }

        /// <inheritdoc />
        protected override Dictionary<string, string>? ProviderHeaders
        {
            get { return new Dictionary<string, string> { { "anthropic-version", Options.AnthropicVersion ?? "2023-06-01" } }; }
        }

        /// <inheritdoc />
        public override async Task<SubjectResponse> SendAsync(SubjectRequest request, CancellationToken token)
        {
            ValidateRequest(request);
            using (ApiExchange exchange = await ModelCallAsync(request, stream => new ApiCall { Url = BaseUrl + "/messages", Body = BuildBody(request, stream) }, () => new AnthropicStreamAssembler(), token).ConfigureAwait(false))
            {
                return Read(exchange, Parse);
            }
        }

        private static int ThinkingBudget(string? effort)
        {
            switch ((effort ?? "").Trim().ToLowerInvariant())
            {
                case "low": return 1024;
                case "medium": return 4096;
                case "high": return 16000;
                default: return 0;
            }
        }

        private static SubjectResponse Parse(JsonElement root)
        {
            SubjectResponse ret = new SubjectResponse();
            ret.ServedModel = ApiJson.GetString(root, "model");
            ret.FinishReason = ApiJson.GetString(root, "stop_reason");
            JsonElement usage = ApiJson.Get(root, "usage");
            if (usage.ValueKind == JsonValueKind.Object)
                ret.Usage = new TokenUsage
                {
                    InputTokens = ApiJson.GetLong(usage, "input_tokens"),
                    OutputTokens = ApiJson.GetLong(usage, "output_tokens"),
                    CachedInputTokens = ApiJson.GetLongOrNull(usage, "cache_read_input_tokens"),
                    CacheWriteTokens = ApiJson.GetLongOrNull(usage, "cache_creation_input_tokens")
                };
            JsonElement content = ApiJson.Get(root, "content");
            if (content.ValueKind != JsonValueKind.Array)
                throw new SubjectException("anthropic response has no content array.", null, false);
            List<string> texts = new List<string>();
            int i = 0;
            foreach (JsonElement block in content.EnumerateArray())
            {
                string? type = ApiJson.GetString(block, "type");
                if (type == "text")
                {
                    texts.Add(ApiJson.GetString(block, "text") ?? "");
                }
                else if (type == "thinking")
                {
                    string? thinking = ApiJson.GetString(block, "thinking");
                    if (!String.IsNullOrEmpty(thinking)) ret.Reasoning = (ret.Reasoning ?? "") + thinking;
                }
                else if (type == "tool_use")
                {
                    JsonElement input = ApiJson.Get(block, "input");
                    string args = input.ValueKind == JsonValueKind.Object ? input.GetRawText() : (input.ValueKind == JsonValueKind.Undefined ? "{}" : input.GetRawText());
                    string name = ApiJson.GetString(block, "name") ?? "";
                    if (input.ValueKind != JsonValueKind.Object && input.ValueKind != JsonValueKind.Undefined) ret.MalformedToolCalls++;
                    else if (String.IsNullOrEmpty(name)) ret.MalformedToolCalls++;
                    string id = ApiJson.GetString(block, "id") ?? ("call_" + i.ToString(CultureInfo.InvariantCulture));
                    ret.ToolCalls.Add(new ToolCall { Id = id, Name = name, ArgumentsJson = args });
                    i++;
                }
            }
            ret.Content = String.Join("", texts);
            return ret;
        }
    }
}
