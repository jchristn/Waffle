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
    /// Subject reached through the Gemini generateContent wire format, with function calling. Gemini function calls
    /// carry no ids, so Waffle assigns call_N ids and maps tool results back by tool name. Thread safe.
    /// </summary>
    public class GeminiSubject : ApiSubjectBase
    {
        /// <summary>
        /// Instantiate the subject.
        /// </summary>
        /// <param name="options">Options. Not null.</param>
        /// <exception cref="ArgumentNullException">Options is null.</exception>
        /// <exception cref="WaffleConfigurationException">Options are invalid.</exception>
        public GeminiSubject(ApiSubjectOptions options)
            : base(options, "gemini", new Uri("https://generativelanguage.googleapis.com/v1beta"), AuthModeEnum.Header, "x-goog-api-key")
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
            List<string> systemParts = new List<string>();
            if (!String.IsNullOrEmpty(request.System)) systemParts.Add(request.System);
            foreach (ChatMessage m in request.Messages)
                if (m.Role == MessageRoleEnum.System && !String.IsNullOrEmpty(m.Content)) systemParts.Add(m.Content);
            if (systemParts.Count > 0)
            {
                JsonObject part = new JsonObject();
                part["text"] = String.Join("\n\n", systemParts);
                JsonObject si = new JsonObject();
                si["parts"] = new JsonArray(part);
                body["systemInstruction"] = si;
            }

            Dictionary<string, string> callNames = new Dictionary<string, string>(StringComparer.Ordinal);
            JsonArray contents = new JsonArray();
            JsonObject? current = null;
            string? currentRole = null;
            foreach (ChatMessage m in request.Messages)
            {
                if (m.Role == MessageRoleEnum.System) continue;
                string role = m.Role == MessageRoleEnum.Assistant ? "model" : "user";
                if (current == null || currentRole != role)
                {
                    current = new JsonObject();
                    current["role"] = role;
                    current["parts"] = new JsonArray();
                    contents.Add((JsonNode)current);
                    currentRole = role;
                }
                JsonArray parts = (JsonArray)current["parts"]!;
                if (m.Role == MessageRoleEnum.Tool)
                {
                    string name = m.Name ?? "";
                    string? known;
                    if (String.IsNullOrEmpty(name) && m.ToolCallId != null && callNames.TryGetValue(m.ToolCallId, out known) && known != null) name = known;
                    JsonObject response = new JsonObject();
                    response["content"] = m.Content;
                    JsonObject fr = new JsonObject();
                    fr["name"] = String.IsNullOrEmpty(name) ? "tool" : name;
                    fr["response"] = response;
                    JsonObject part = new JsonObject();
                    part["functionResponse"] = fr;
                    parts.Add((JsonNode)part);
                }
                else if (m.Role == MessageRoleEnum.Assistant && ApiJson.AppendArray(m.ProviderContent, parts))
                {
                    foreach (ToolCall tc in m.ToolCalls ?? new List<ToolCall>()) callNames[tc.Id] = tc.Name;
                }
                else
                {
                    if (!String.IsNullOrEmpty(m.Content))
                    {
                        JsonObject text = new JsonObject();
                        text["text"] = m.Content;
                        parts.Add((JsonNode)text);
                    }
                    if (m.Role == MessageRoleEnum.Assistant && m.ToolCalls != null)
                    {
                        foreach (ToolCall tc in m.ToolCalls)
                        {
                            callNames[tc.Id] = tc.Name;
                            JsonObject fc = new JsonObject();
                            fc["name"] = tc.Name;
                            fc["args"] = ApiJson.ObjectOrEmpty(tc.ArgumentsJson);
                            JsonObject part = new JsonObject();
                            part["functionCall"] = fc;
                            parts.Add((JsonNode)part);
                        }
                    }
                    if (parts.Count == 0)
                    {
                        JsonObject empty = new JsonObject();
                        empty["text"] = " ";
                        parts.Add((JsonNode)empty);
                    }
                }
            }
            body["contents"] = contents;

            if (Options.EnableTools && request.Tools != null && request.Tools.Count > 0)
            {
                JsonArray decls = new JsonArray();
                foreach (ToolDefinition def in request.Tools)
                {
                    JsonObject d = new JsonObject();
                    d["name"] = def.Name;
                    d["description"] = def.Description;
                    d["parameters"] = ApiJson.Schema(def.ParametersSchemaJson);
                    decls.Add((JsonNode)d);
                }
                JsonObject tool = new JsonObject();
                tool["functionDeclarations"] = decls;
                body["tools"] = new JsonArray(tool);
            }

            SamplingSettings s = request.Sampling ?? new SamplingSettings();
            JsonObject gen = new JsonObject();
            if (s.Temperature != null) gen["temperature"] = s.Temperature.Value;
            if (s.TopP != null) gen["topP"] = s.TopP.Value;
            if (s.MaxTokens != null) gen["maxOutputTokens"] = s.MaxTokens.Value;
            if (s.Seed != null) gen["seed"] = s.Seed.Value;
            if (gen.Count > 0) body["generationConfig"] = gen;
            return body.ToJsonString();
        }

        /// <inheritdoc />
        public override async Task<SubjectResponse> SendAsync(SubjectRequest request, CancellationToken token)
        {
            ValidateRequest(request);
            string model = Options.Model.StartsWith("models/", StringComparison.Ordinal) ? Options.Model.Substring(7) : Options.Model;
            string url = BaseUrl + "/models/" + Uri.EscapeDataString(model);
            // The body is the same either way: Gemini streams from another method.
            string body = BuildBody(request);
            using (ApiExchange exchange = await ModelCallAsync(request, stream => new ApiCall { Url = url + (stream ? ":streamGenerateContent?alt=sse" : ":generateContent"), Body = body }, () => new GeminiStreamAssembler(), token).ConfigureAwait(false))
            {
                return Read(exchange, Parse);
            }
        }

        private static SubjectResponse Parse(JsonElement root)
        {
            SubjectResponse ret = new SubjectResponse();
            ret.ServedModel = ApiJson.GetString(root, "modelVersion");
            JsonElement usage = ApiJson.Get(root, "usageMetadata");
            if (usage.ValueKind == JsonValueKind.Object)
            {
                long? thoughts = ApiJson.GetLongOrNull(usage, "thoughtsTokenCount");
                ret.Usage = new TokenUsage
                {
                    InputTokens = ApiJson.GetLong(usage, "promptTokenCount"),
                    // Gemini counts and names thoughts apart, but bills them as output.
                    OutputTokens = Guard.Add(ApiJson.GetLong(usage, "candidatesTokenCount"), thoughts ?? 0),
                    CachedInputTokens = ApiJson.GetLongOrNull(usage, "cachedContentTokenCount"),
                    ReasoningTokens = thoughts
                };
            }
            JsonElement candidates = ApiJson.Get(root, "candidates");
            if (candidates.ValueKind != JsonValueKind.Array || candidates.GetArrayLength() < 1)
                throw new SubjectException("gemini response has no candidates.", null, false);
            JsonElement cand = candidates[0];
            ret.FinishReason = ApiJson.GetString(cand, "finishReason");
            JsonElement parts = ApiJson.Get(ApiJson.Get(cand, "content"), "parts");
            List<string> texts = new List<string>();
            if (parts.ValueKind == JsonValueKind.Array)
            {
                int i = 0;
                bool signed = false;
                foreach (JsonElement part in parts.EnumerateArray())
                {
                    if (!String.IsNullOrEmpty(ApiJson.GetString(part, "thoughtSignature"))) signed = true;
                    string? text = ApiJson.GetString(part, "text");
                    JsonElement thought = ApiJson.Get(part, "thought");
                    if (text != null && thought.ValueKind != JsonValueKind.True) texts.Add(text);
                    else if (!String.IsNullOrEmpty(text)) ret.Reasoning = (ret.Reasoning ?? "") + text;
                    JsonElement fc = ApiJson.Get(part, "functionCall");
                    if (fc.ValueKind == JsonValueKind.Object)
                    {
                        string name = ApiJson.GetString(fc, "name") ?? "";
                        JsonElement args = ApiJson.Get(fc, "args");
                        string argsJson = args.ValueKind == JsonValueKind.Undefined ? "{}" : args.GetRawText();
                        if ((args.ValueKind != JsonValueKind.Object && args.ValueKind != JsonValueKind.Undefined) || String.IsNullOrEmpty(name)) ret.MalformedToolCalls++;
                        ret.ToolCalls.Add(new ToolCall { Id = "call_" + i.ToString(CultureInfo.InvariantCulture), Name = name, ArgumentsJson = argsJson });
                        i++;
                    }
                }
                // Signatures belong to the part they came with, so the parts go back as they arrived.
                if (signed && ret.MalformedToolCalls == 0) ret.ProviderContent = parts.GetRawText();
            }
            ret.Content = String.Join("", texts);
            return ret;
        }
    }
}
