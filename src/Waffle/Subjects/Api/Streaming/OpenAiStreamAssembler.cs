namespace Waffle.Subjects.Api.Streaming
{
    using System;
    using System.Collections.Generic;
    using System.Text;
    using System.Text.Json;
    using System.Text.Json.Nodes;

    /// <summary>
    /// Assembles Chat Completions chunks. Servers differ in how they number tool calls, so a call is found by index and
    /// id together: a new id under a used index starts another call, and a chunk without an index continues the last one.
    /// </summary>
    internal sealed class OpenAiStreamAssembler : IStreamAssembler
    {
        private readonly StringBuilder _Content = new StringBuilder();
        private readonly StringBuilder _Reasoning = new StringBuilder();
        private readonly List<StreamToolCall> _Calls = new List<StreamToolCall>();
        private string _ReasoningField = "reasoning_content";
        private string? _Id = null;
        private string? _Model = null;
        private string? _FinishReason = null;
        private JsonNode? _Usage = null;
        private bool _AnyChoice = false;

        public bool Complete
        {
            get { return _FinishReason != null; }
        }

        public StreamPartEnum Accept(JsonElement data)
        {
            _Id ??= ApiJson.GetString(data, "id");
            _Model ??= ApiJson.GetString(data, "model");
            JsonElement usage = ApiJson.Get(data, "usage");
            if (usage.ValueKind == JsonValueKind.Object) _Usage = JsonText.Node(usage);
            JsonElement choices = ApiJson.Get(data, "choices");
            if (choices.ValueKind != JsonValueKind.Array) return StreamPartEnum.None;
            StreamPartEnum ret = StreamPartEnum.None;
            foreach (JsonElement choice in choices.EnumerateArray())
            {
                if (ApiJson.GetLong(choice, "index") != 0) continue;
                _AnyChoice = true;
                _FinishReason = ApiJson.GetString(choice, "finish_reason") ?? _FinishReason;
                JsonElement delta = ApiJson.Get(choice, "delta");
                string? field = OpenAiReasoning.Field(delta);
                string? reasoning = field == null ? null : ApiJson.GetString(delta, field);
                if (!String.IsNullOrEmpty(reasoning))
                {
                    if (_Reasoning.Length < 1) _ReasoningField = field!;
                    _Reasoning.Append(reasoning);
                    ret = StreamPartEnum.Reasoning;
                }
                string? content = ApiJson.GetString(delta, "content");
                if (!String.IsNullOrEmpty(content))
                {
                    _Content.Append(content);
                    ret = StreamPartEnum.Text;
                }
                JsonElement calls = ApiJson.Get(delta, "tool_calls");
                if (calls.ValueKind != JsonValueKind.Array) continue;
                foreach (JsonElement call in calls.EnumerateArray())
                {
                    AcceptCall(call);
                    ret = StreamPartEnum.ToolCall;
                }
            }
            return ret;
        }

        public JsonObject Build()
        {
            JsonObject message = new JsonObject();
            message["role"] = "assistant";
            message["content"] = _Content.Length > 0 ? _Content.ToString() : null;
            if (_Reasoning.Length > 0) message[_ReasoningField] = _Reasoning.ToString();
            if (_Calls.Count > 0)
            {
                JsonArray calls = new JsonArray();
                foreach (StreamToolCall c in _Calls)
                {
                    JsonObject fn = new JsonObject();
                    fn["name"] = c.Name ?? "";
                    fn["arguments"] = c.Arguments.ToString();
                    JsonObject call = new JsonObject();
                    if (c.Id != null) call["id"] = c.Id;
                    call["type"] = "function";
                    call["function"] = fn;
                    calls.Add((JsonNode)call);
                }
                message["tool_calls"] = calls;
            }
            JsonArray choices = new JsonArray();
            if (_AnyChoice)
            {
                JsonObject choice = new JsonObject();
                choice["index"] = 0;
                choice["message"] = message;
                choice["finish_reason"] = _FinishReason;
                choices.Add((JsonNode)choice);
            }
            JsonObject root = new JsonObject();
            if (_Id != null) root["id"] = _Id;
            if (_Model != null) root["model"] = _Model;
            root["choices"] = choices;
            if (_Usage != null) root["usage"] = _Usage.DeepClone();
            return root;
        }

        private void AcceptCall(JsonElement call)
        {
            string? id = ApiJson.GetString(call, "id");
            if (id != null && id.Length < 1) id = null;
            JsonElement indexElement = ApiJson.Get(call, "index");
            int index;
            bool hasIndex = indexElement.ValueKind == JsonValueKind.Number && indexElement.TryGetInt32(out index);
            index = hasIndex ? indexElement.GetInt32() : -1;
            StreamToolCall? target = null;
            for (int i = _Calls.Count - 1; i >= 0 && target == null; i--)
            {
                StreamToolCall c = _Calls[i];
                if (hasIndex && c.Index != index) continue;
                if (id != null && c.Id != null && c.Id != id) break;
                target = c;
            }
            if (target == null)
            {
                target = new StreamToolCall { Index = hasIndex ? index : _Calls.Count };
                _Calls.Add(target);
            }
            target.Id ??= id;
            JsonElement fn = ApiJson.Get(call, "function");
            if (String.IsNullOrEmpty(target.Name)) target.Name = ApiJson.GetString(fn, "name");
            JsonElement args = ApiJson.Get(fn, "arguments");
            if (args.ValueKind == JsonValueKind.String) target.Arguments.Append(args.GetString());
            else if (args.ValueKind == JsonValueKind.Object) target.Arguments.Append(args.GetRawText());
        }
    }
}
