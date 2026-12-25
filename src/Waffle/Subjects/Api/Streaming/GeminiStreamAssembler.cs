namespace Waffle.Subjects.Api.Streaming
{
    using System;
    using System.Text.Json;
    using System.Text.Json.Nodes;

    /// <summary>
    /// Assembles streamGenerateContent events, each of which is a partial GenerateContentResponse.
    /// </summary>
    internal sealed class GeminiStreamAssembler : IStreamAssembler
    {
        private readonly JsonArray _Parts = new JsonArray();
        private JsonNode? _Usage = null;
        private JsonNode? _PromptFeedback = null;
        private string? _ModelVersion = null;
        private string? _ResponseId = null;
        private string? _FinishReason = null;
        private bool _AnyCandidate = false;

        public bool Complete
        {
            get { return _FinishReason != null || (_PromptFeedback != null && !_AnyCandidate); }
        }

        public StreamPartEnum Accept(JsonElement data)
        {
            _ModelVersion = ApiJson.GetString(data, "modelVersion") ?? _ModelVersion;
            _ResponseId ??= ApiJson.GetString(data, "responseId");
            JsonElement usage = ApiJson.Get(data, "usageMetadata");
            if (usage.ValueKind == JsonValueKind.Object) _Usage = JsonNode.Parse(usage.GetRawText());
            JsonElement feedback = ApiJson.Get(data, "promptFeedback");
            if (feedback.ValueKind == JsonValueKind.Object) _PromptFeedback = JsonNode.Parse(feedback.GetRawText());
            JsonElement candidates = ApiJson.Get(data, "candidates");
            if (candidates.ValueKind != JsonValueKind.Array) return StreamPartEnum.None;
            StreamPartEnum ret = StreamPartEnum.None;
            foreach (JsonElement candidate in candidates.EnumerateArray())
            {
                if (ApiJson.GetLong(candidate, "index") != 0) continue;
                _AnyCandidate = true;
                _FinishReason = ApiJson.GetString(candidate, "finishReason") ?? _FinishReason;
                JsonElement parts = ApiJson.Get(ApiJson.Get(candidate, "content"), "parts");
                if (parts.ValueKind != JsonValueKind.Array) continue;
                foreach (JsonElement part in parts.EnumerateArray())
                {
                    _Parts.Add(JsonNode.Parse(part.GetRawText()));
                    if (ApiJson.Get(part, "functionCall").ValueKind == JsonValueKind.Object) ret = StreamPartEnum.ToolCall;
                    else if (!String.IsNullOrEmpty(ApiJson.GetString(part, "text"))) ret = ApiJson.Get(part, "thought").ValueKind == JsonValueKind.True ? StreamPartEnum.Reasoning : StreamPartEnum.Text;
                }
            }
            return ret;
        }

        public JsonObject Build()
        {
            JsonObject root = new JsonObject();
            JsonArray candidates = new JsonArray();
            if (_AnyCandidate)
            {
                JsonObject content = new JsonObject();
                content["role"] = "model";
                content["parts"] = _Parts.DeepClone();
                JsonObject candidate = new JsonObject();
                candidate["content"] = content;
                candidate["finishReason"] = _FinishReason;
                candidates.Add((JsonNode)candidate);
            }
            root["candidates"] = candidates;
            if (_PromptFeedback != null) root["promptFeedback"] = _PromptFeedback.DeepClone();
            if (_Usage != null) root["usageMetadata"] = _Usage.DeepClone();
            if (_ModelVersion != null) root["modelVersion"] = _ModelVersion;
            if (_ResponseId != null) root["responseId"] = _ResponseId;
            return root;
        }
    }
}
