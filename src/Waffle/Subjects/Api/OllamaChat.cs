namespace Waffle.Subjects.Api
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.Json;
    using System.Text.Json.Nodes;
    using System.Text.RegularExpressions;
    using Waffle.Cases;

    /// <summary>
    /// The messages of Ollama's own chat API (POST /api/chat). Thread safe (stateless).
    /// </summary>
    internal static class OllamaChat
    {
        // Ids that OpenAiCompatibleSubject gives to calls without one. They repeat in each answer, so they must not reach the server.
        private static readonly Regex _OwnId = new Regex("^call_[0-9]{1,6}$", RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));

        /// <summary>
        /// Build the body of a request.
        /// </summary>
        internal static string Build(SubjectRequest request, string model, bool enableTools, bool stream)
        {
            ArgumentNullException.ThrowIfNull(request);
            ArgumentException.ThrowIfNullOrWhiteSpace(model);
            JsonObject body = new JsonObject();
            body["model"] = model;
            JsonArray messages = new JsonArray();
            if (!String.IsNullOrEmpty(request.System)) messages.Add((JsonNode)Message("system", request.System));
            for (int i = 0; i < request.Messages.Count; i++) messages.Add((JsonNode)Message(request.Messages, i));
            body["messages"] = messages;
            if (enableTools && request.Tools.Count > 0)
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

            SamplingSettings s = request.Sampling;
            JsonObject options = new JsonObject();
            if (s.Temperature != null) options["temperature"] = s.Temperature.Value;
            if (s.TopP != null) options["top_p"] = s.TopP.Value;
            if (s.MaxTokens != null) options["num_predict"] = s.MaxTokens.Value;
            if (s.Seed != null) options["seed"] = s.Seed.Value;
            if (options.Count > 0) body["options"] = options;
            if (!String.IsNullOrWhiteSpace(s.ReasoningEffort)) body["think"] = Think(s.ReasoningEffort);
            body["stream"] = stream;
            return body.ToJsonString();
        }

        /// <summary>
        /// Token counts of a response, or null when it has none.
        /// </summary>
        internal static TokenUsage? Usage(JsonElement root)
        {
            long? input = ApiJson.GetLongOrNull(root, "prompt_eval_count");
            long? output = ApiJson.GetLongOrNull(root, "eval_count");
            if (input == null && output == null) return null;
            return new TokenUsage { InputTokens = input ?? 0, OutputTokens = output ?? 0, CachedInputTokens = ApiJson.GetLongOrNull(root, "prompt_eval_cached_count") };
        }

        /// <summary>
        /// The finish reason that the OpenAI-compatible API of Ollama gives for a done_reason: tool calls replace only a normal end.
        /// </summary>
        internal static string? FinishReason(string? doneReason, bool calls)
        {
            string? reason = String.IsNullOrEmpty(doneReason) ? null : doneReason;
            return calls && (reason == null || reason == "stop") ? "tool_calls" : reason;
        }

        /// <summary>
        /// What to keep of the thinking before a tool call, for ChatMessage.ProviderContent.
        /// </summary>
        internal static string? Keep(string? thinking)
        {
            if (String.IsNullOrEmpty(thinking)) return null;
            JsonObject kept = new JsonObject();
            kept["thinking"] = thinking;
            JsonArray ret = new JsonArray();
            ret.Add((JsonNode)kept);
            return ret.ToJsonString();
        }

        // The same values as reasoning_effort of the OpenAI-compatible API, so that a setting means the same with both.
        private static JsonNode Think(string effort)
        {
            string value = effort.Trim();
            switch (value.ToLowerInvariant())
            {
                case "none": return JsonValue.Create(false);
                case "minimal": return JsonValue.Create("low");
                case "xhigh":
                case "ultra": return JsonValue.Create("max");
                default: return JsonValue.Create(value);
            }
        }

        private static JsonObject Message(string role, string? content)
        {
            JsonObject ret = new JsonObject();
            ret["role"] = role;
            ret["content"] = content ?? "";
            return ret;
        }

        private static JsonObject Message(List<ChatMessage> messages, int at)
        {
            ChatMessage m = messages[at];
            switch (m.Role)
            {
                case MessageRoleEnum.System: return Message("system", m.Content);
                case MessageRoleEnum.User: return Message("user", m.Content);
                case MessageRoleEnum.Assistant: return Assistant(m);
                default:
                    JsonObject tool = Message("tool", m.Content);
                    string? name = String.IsNullOrEmpty(m.Name) ? NameOf(messages, at, m.ToolCallId) : m.Name;
                    if (!String.IsNullOrEmpty(name)) tool["tool_name"] = name;
                    if (IsForeign(m.ToolCallId)) tool["tool_call_id"] = m.ToolCallId;
                    return tool;
            }
        }

        private static JsonObject Assistant(ChatMessage m)
        {
            JsonObject ret = Message("assistant", m.Content);
            if (m.ToolCalls == null || m.ToolCalls.Count < 1) return ret;
            JsonArray kept = new JsonArray();
            if (ApiJson.AppendArray(m.ProviderContent, kept) && kept.Count == 1 && kept[0]!["thinking"] is JsonValue value && value.TryGetValue(out string? thinking) && !String.IsNullOrEmpty(thinking))
                ret["thinking"] = thinking;
            JsonArray calls = new JsonArray();
            foreach (ToolCall tc in m.ToolCalls)
            {
                JsonObject fn = new JsonObject();
                fn["index"] = calls.Count;
                fn["name"] = tc.Name;
                fn["arguments"] = ApiJson.ObjectOrEmpty(tc.ArgumentsJson);
                JsonObject call = new JsonObject();
                if (IsForeign(tc.Id)) call["id"] = tc.Id;
                call["type"] = "function";
                call["function"] = fn;
                calls.Add((JsonNode)call);
            }
            ret["tool_calls"] = calls;
            return ret;
        }

        private static bool IsForeign(string? id)
        {
            return !String.IsNullOrEmpty(id) && !_OwnId.IsMatch(id);
        }

        // The latest call with the id, because own ids repeat.
        private static string? NameOf(List<ChatMessage> messages, int before, string? id)
        {
            if (String.IsNullOrEmpty(id)) return null;
            for (int i = before - 1; i >= 0; i--)
            {
                ToolCall? call = messages[i].ToolCalls?.FirstOrDefault(c => String.Equals(c.Id, id, StringComparison.Ordinal));
                if (call != null) return call.Name;
            }
            return null;
        }
    }
}
