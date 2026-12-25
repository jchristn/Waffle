namespace Test.Shared.Server.Support
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.Json;
    using Test.Shared.Core;

    /// <summary>
    /// Result of a tool call.
    /// </summary>
    public sealed class McpToolReply
    {
        private readonly string _Tool;

        /// <summary>
        /// Whether the tool reports an error.
        /// </summary>
        public bool IsError { get; }

        /// <summary>
        /// Structured content.
        /// </summary>
        public JsonElement Json { get; }

        /// <summary>
        /// The same content as text.
        /// </summary>
        public string Text { get; }

        /// <summary>
        /// Read a result.
        /// </summary>
        /// <param name="tool">Tool.</param>
        /// <param name="result">Result of <c>tools/call</c>.</param>
        public McpToolReply(string tool, JsonElement result)
        {
            _Tool = tool ?? throw new ArgumentNullException(nameof(tool));
            IsError = result.TryGetProperty("isError", out JsonElement error) && error.ValueKind == JsonValueKind.True;
            Text = result.GetProperty("content")[0].GetProperty("text").GetString()!;
            Json = result.GetProperty("structuredContent");
            CoreAssert.Equal(JsonSerializer.Serialize(JsonDocument.Parse(Text).RootElement), JsonSerializer.Serialize(Json), tool + ": text and structured content");
        }

        /// <summary>
        /// Fail unless the call succeeded.
        /// </summary>
        /// <returns>This result.</returns>
        public McpToolReply Good()
        {
            CoreAssert.True(!IsError, _Tool + " failed: " + Text);
            return this;
        }

        /// <summary>
        /// Fail unless the call failed with a code, a message, a request id and a next step.
        /// </summary>
        /// <param name="code">Code.</param>
        /// <param name="field">Field that must be named, or null.</param>
        /// <param name="reason">Code of that field, or null.</param>
        /// <returns>This result.</returns>
        public McpToolReply Fails(string code, string? field = null, string? reason = null)
        {
            CoreAssert.True(IsError, _Tool + " should fail with " + code + " but gave " + (Text.Length > 300 ? Text.Substring(0, 300) : Text));
            CoreAssert.Equal(code, Json.GetProperty("code").GetString(), _Tool + " code in " + Text);
            foreach (string name in new string[] { "message", "requestId", "nextStep" }) CoreAssert.True(!String.IsNullOrWhiteSpace(Json.GetProperty(name).GetString()), _Tool + " error without " + name);
            if (field == null) return this;
            List<JsonElement> fields = Json.GetProperty("fields").EnumerateArray().Where(f => f.GetProperty("field").GetString() == field).ToList();
            CoreAssert.True(fields.Count > 0 && (reason == null || fields.Any(f => f.GetProperty("code").GetString() == reason)), _Tool + ": expected " + reason + " for " + field + " in " + Text);
            return this;
        }
    }
}
