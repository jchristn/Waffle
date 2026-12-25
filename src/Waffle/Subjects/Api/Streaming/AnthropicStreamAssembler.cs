namespace Waffle.Subjects.Api.Streaming
{
    using System;
    using System.Collections.Generic;
    using System.Text.Json;
    using System.Text.Json.Nodes;

    /// <summary>
    /// Assembles Anthropic Messages events. Unknown events and delta types are ignored, as the API's versioning policy
    /// asks. Usage in message_delta is cumulative, so its values replace earlier ones.
    /// </summary>
    internal sealed class AnthropicStreamAssembler : IStreamAssembler
    {
        private readonly SortedDictionary<long, AnthropicStreamBlock> _Blocks = new SortedDictionary<long, AnthropicStreamBlock>();
        private JsonObject _Message = new JsonObject();
        private bool _Complete = false;

        public bool Complete
        {
            get { return _Complete; }
        }

        public StreamPartEnum Accept(JsonElement data)
        {
            switch (ApiJson.GetString(data, "type"))
            {
                case "message_start":
                    JsonElement message = ApiJson.Get(data, "message");
                    if (message.ValueKind == JsonValueKind.Object) _Message = ApiJson.ObjectOrEmpty(message.GetRawText());
                    return StreamPartEnum.None;
                case "content_block_start":
                    JsonElement block = ApiJson.Get(data, "content_block");
                    _Blocks[ApiJson.GetLong(data, "index")] = new AnthropicStreamBlock(block.ValueKind == JsonValueKind.Object ? ApiJson.ObjectOrEmpty(block.GetRawText()) : new JsonObject());
                    return ApiJson.GetString(block, "type") == "tool_use" ? StreamPartEnum.ToolCall : StreamPartEnum.None;
                case "content_block_delta":
                    return AcceptDelta(data);
                case "message_delta":
                    Merge(ApiJson.Get(data, "delta"), _Message);
                    JsonElement usage = ApiJson.Get(data, "usage");
                    if (usage.ValueKind == JsonValueKind.Object)
                    {
                        if (_Message["usage"] is not JsonObject) _Message["usage"] = new JsonObject();
                        Merge(usage, (JsonObject)_Message["usage"]!);
                    }
                    return StreamPartEnum.None;
                case "message_stop":
                    _Complete = true;
                    return StreamPartEnum.None;
                default:
                    return StreamPartEnum.None;
            }
        }

        public JsonObject Build()
        {
            JsonArray content = new JsonArray();
            foreach (AnthropicStreamBlock b in _Blocks.Values)
            {
                JsonObject block = (JsonObject)b.Start.DeepClone();
                string type = Text(block["type"]);
                if (type == "text")
                {
                    block["text"] = Text(block["text"]) + b.Text;
                }
                else if (type == "thinking")
                {
                    block["thinking"] = Text(block["thinking"]) + b.Thinking;
                    if (b.Signature != null) block["signature"] = b.Signature;
                }
                else if (b.Input.Length > 0)
                {
                    // Invalid JSON is kept as text, which the response parser counts as a malformed call.
                    string input = b.Input.ToString();
                    block["input"] = ApiJson.TryParse(input) ?? JsonValue.Create(input);
                }
                content.Add((JsonNode)block);
            }
            JsonObject root = (JsonObject)_Message.DeepClone();
            root["content"] = content;
            return root;
        }

        private static string Text(JsonNode? node)
        {
            return node is JsonValue value && value.TryGetValue(out string? text) ? text ?? "" : "";
        }

        private StreamPartEnum AcceptDelta(JsonElement data)
        {
            AnthropicStreamBlock? block;
            if (!_Blocks.TryGetValue(ApiJson.GetLong(data, "index"), out block)) return StreamPartEnum.None;
            JsonElement delta = ApiJson.Get(data, "delta");
            switch (ApiJson.GetString(delta, "type"))
            {
                case "text_delta":
                    string text = ApiJson.GetString(delta, "text") ?? "";
                    block.Text.Append(text);
                    return text.Length > 0 ? StreamPartEnum.Text : StreamPartEnum.None;
                case "input_json_delta":
                    block.Input.Append(ApiJson.GetString(delta, "partial_json"));
                    return StreamPartEnum.ToolCall;
                case "thinking_delta":
                    // Models that omit their thinking still send empty deltas while they think.
                    block.Thinking.Append(ApiJson.GetString(delta, "thinking"));
                    return StreamPartEnum.Reasoning;
                case "signature_delta":
                    block.Signature = ApiJson.GetString(delta, "signature");
                    return StreamPartEnum.None;
                default:
                    return StreamPartEnum.None;
            }
        }

        private static void Merge(JsonElement from, JsonObject to)
        {
            if (from.ValueKind != JsonValueKind.Object) return;
            foreach (JsonProperty p in from.EnumerateObject())
                if (p.Value.ValueKind != JsonValueKind.Null) to[p.Name] = JsonText.Node(p.Value);
        }
    }
}
