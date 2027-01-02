namespace Waffle.Subjects.ToolServer
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;
    using System.Text.Json;
    using System.Text.Json.Nodes;
    using Waffle.Cases;
    using Waffle.Subjects.Api;
    using Waffle.Subjects.ToolLoop;

    /// <summary>
    /// The messages of the Model Context Protocol that a server with tools needs: initialize, ping, tools/list and tools/call.
    /// Revision 2026-07-28 has no handshake. A client that tries it first gets a 400 without a body, on which the
    /// specification tells it to go back to initialize. Thread safe (stateless).
    /// </summary>
    internal static class ToolServerProtocol
    {
        private const int _MaxBatch = 100;
        private static readonly string[] _Versions = new string[] { "2025-11-25", "2025-06-18", "2025-03-26" };

        /// <summary>
        /// Answer the body of a request.
        /// </summary>
        /// <param name="server">Server. Not null.</param>
        /// <param name="version">Value of the header MCP-Protocol-Version, or null.</param>
        /// <param name="body">Body. Not null.</param>
        /// <param name="status">HTTP status.</param>
        /// <returns>Body of the answer, or null for none.</returns>
        internal static byte[]? Answer(CaseToolServer server, string? version, byte[] body, out int status)
        {
            ArgumentNullException.ThrowIfNull(server);
            ArgumentNullException.ThrowIfNull(body);
            status = 200;
            JsonDocument doc;
            try
            {
                doc = JsonText.Parse(Encoding.UTF8.GetString(body));
            }
            catch (JsonException)
            {
                status = 400;
                return Bytes(Error(null, -32700, "Parse error"));
            }
            using (doc)
            {
                JsonElement root = doc.RootElement;
                bool batch = root.ValueKind == JsonValueKind.Array;
                List<JsonElement> messages = batch ? root.EnumerateArray().ToList() : new List<JsonElement> { root };
                if (messages.Count < 1 || messages.Count > _MaxBatch || messages.Any(m => m.ValueKind != JsonValueKind.Object))
                {
                    status = 400;
                    return Bytes(Error(null, -32600, "Invalid Request"));
                }
                bool starts = messages.Any(m => ApiJson.GetString(m, "method") == "initialize");
                if (!starts && (version != null && !_Versions.Contains(version) || messages.Any(m => ApiJson.GetString(m, "method") == "server/discover")))
                {
                    status = 400;
                    return null;
                }
                List<JsonObject> answers = new List<JsonObject>();
                foreach (JsonElement message in messages)
                {
                    JsonObject? answer = One(server, message);
                    if (answer != null) answers.Add(answer);
                }
                if (answers.Count < 1)
                {
                    status = 202;
                    return null;
                }
                return Bytes(batch ? new JsonArray(answers.ToArray<JsonNode?>()) : answers[0]);
            }
        }

        private static JsonObject? One(CaseToolServer server, JsonElement message)
        {
            JsonElement id = ApiJson.Get(message, "id");
            string? method = ApiJson.GetString(message, "method");
            // Notifications have no id, and answers of the client have no method. Neither gets an answer.
            if (id.ValueKind == JsonValueKind.Undefined || (method == null && (Has(message, "result") || Has(message, "error")))) return null;
            if (id.ValueKind != JsonValueKind.String && id.ValueKind != JsonValueKind.Number) return Error(null, -32600, "Invalid Request");
            if (method == null) return Error(id, -32600, "Invalid Request");
            JsonElement parameters = ApiJson.Get(message, "params");
            switch (method)
            {
                case "initialize":
                    string asked = ApiJson.GetString(parameters, "protocolVersion") ?? "";
                    return Result(id, new JsonObject
                    {
                        ["protocolVersion"] = _Versions.Contains(asked) ? asked : _Versions[0],
                        ["capabilities"] = new JsonObject { ["tools"] = new JsonObject() },
                        ["serverInfo"] = new JsonObject { ["name"] = ToolServerEndpoint.ServerName, ["version"] = "1.0.0" }
                    });
                case "ping":
                    return Result(id, new JsonObject());
                case "tools/list":
                    return Result(id, new JsonObject { ["tools"] = new JsonArray(server.List().Select(Tool).ToArray<JsonNode?>()) });
                case "tools/call":
                    string? name = ApiJson.GetString(parameters, "name");
                    if (name == null) return Error(id, -32602, "The name of the tool is missing.");
                    JsonElement given = ApiJson.Get(parameters, "arguments");
                    string arguments = given.ValueKind == JsonValueKind.Undefined || given.ValueKind == JsonValueKind.Null ? "{}" : given.GetRawText();
                    ToolExecutionResult result = server.Call(name, arguments);
                    return Result(id, new JsonObject
                    {
                        ["content"] = new JsonArray(new JsonObject { ["type"] = "text", ["text"] = result.Result }),
                        ["isError"] = result.IsError
                    });
                default:
                    return Error(id, -32601, "Method not found");
            }
        }

        // No annotations: an API model does not learn either which tools are destructive.
        private static JsonObject Tool(ToolDefinition tool)
        {
            return new JsonObject
            {
                ["name"] = tool.Name,
                ["description"] = tool.Description,
                ["inputSchema"] = ApiJson.Schema(tool.ParametersSchemaJson),
                // Claude Code writes longer results to a file, which the model could not read here.
                ["_meta"] = new JsonObject { ["anthropic/maxResultSizeChars"] = 500000 }
            };
        }

        private static bool Has(JsonElement message, string name)
        {
            return ApiJson.Get(message, name).ValueKind != JsonValueKind.Undefined;
        }

        private static JsonObject Result(JsonElement id, JsonObject result)
        {
            return new JsonObject { ["jsonrpc"] = "2.0", ["id"] = JsonText.Node(id), ["result"] = result };
        }

        private static JsonObject Error(JsonElement? id, int code, string message)
        {
            return new JsonObject { ["jsonrpc"] = "2.0", ["id"] = id == null ? null : JsonText.Node(id.Value), ["error"] = new JsonObject { ["code"] = code, ["message"] = message } };
        }

        private static byte[] Bytes(JsonNode node)
        {
            return Encoding.UTF8.GetBytes(node.ToJsonString());
        }
    }
}
