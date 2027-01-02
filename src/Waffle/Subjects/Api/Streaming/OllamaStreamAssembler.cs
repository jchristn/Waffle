namespace Waffle.Subjects.Api.Streaming
{
    using System;
    using System.Collections.Generic;
    using System.Text;
    using System.Text.Json;
    using System.Text.Json.Nodes;

    /// <summary>
    /// Assembles the documents of a streamed chat of Ollama's own API. Each carries a piece of the message, tool calls arrive whole, and the
    /// last one has done, the reason and the counts.
    /// </summary>
    internal sealed class OllamaStreamAssembler : IStreamAssembler
    {
        private readonly StringBuilder _Content = new StringBuilder();
        private readonly StringBuilder _Thinking = new StringBuilder();
        private readonly List<JsonNode> _Calls = new List<JsonNode>();
        private JsonObject _Last = new JsonObject();
        private bool _AnyMessage = false;
        private bool _Complete = false;

        public bool Complete
        {
            get { return _Complete; }
        }

        public StreamPartEnum Accept(JsonElement data)
        {
            StreamPartEnum ret = StreamPartEnum.None;
            _Complete |= ApiJson.Get(data, "done").ValueKind == JsonValueKind.True;
            if (data.ValueKind == JsonValueKind.Object) _Last = ApiJson.ObjectOrEmpty(data.GetRawText());
            JsonElement message = ApiJson.Get(data, "message");
            if (message.ValueKind != JsonValueKind.Object) return ret;
            _AnyMessage = true;
            string? thinking = ApiJson.GetString(message, "thinking");
            if (!String.IsNullOrEmpty(thinking))
            {
                _Thinking.Append(thinking);
                ret = StreamPartEnum.Reasoning;
            }
            string? content = ApiJson.GetString(message, "content");
            if (!String.IsNullOrEmpty(content))
            {
                _Content.Append(content);
                ret = StreamPartEnum.Text;
            }
            JsonElement calls = ApiJson.Get(message, "tool_calls");
            if (calls.ValueKind != JsonValueKind.Array) return ret;
            foreach (JsonElement call in calls.EnumerateArray())
            {
                JsonNode? node = JsonText.Node(call);
                if (node == null) continue;
                _Calls.Add(node);
                ret = StreamPartEnum.ToolCall;
            }
            return ret;
        }

        public JsonObject Build()
        {
            JsonObject root = (JsonObject)_Last.DeepClone();
            root.Remove("message");
            if (!_AnyMessage) return root;
            JsonObject message = new JsonObject();
            message["role"] = "assistant";
            message["content"] = _Content.ToString();
            if (_Thinking.Length > 0) message["thinking"] = _Thinking.ToString();
            if (_Calls.Count > 0)
            {
                JsonArray calls = new JsonArray();
                foreach (JsonNode call in _Calls) calls.Add(call.DeepClone());
                message["tool_calls"] = calls;
            }
            root["message"] = message;
            return root;
        }
    }
}
