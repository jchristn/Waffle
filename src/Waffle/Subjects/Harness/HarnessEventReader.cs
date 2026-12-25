namespace Waffle.Subjects.Harness
{
    using System;
    using System.Text.Json;
    using Waffle.Subjects.Api;

    /// <summary>
    /// Reads what the harnesses have in common from their JSON output: the type of an event, the tool it is about, the
    /// session and the number of turns and tool calls. Unknown output is not an error.
    /// </summary>
    internal static class HarnessEventReader
    {
        private static readonly string[] _SessionNames = new string[] { "session_id", "sessionId", "sessionID", "thread_id" };

        /// <summary>
        /// Name the type and the tool of one line of output.
        /// </summary>
        /// <param name="line">Line. Not null.</param>
        /// <param name="tool">Tool, or null.</param>
        /// <returns>Type as the harness names it, or text for a line that is not a JSON object.</returns>
        internal static string Describe(string line, out string? tool)
        {
            ArgumentNullException.ThrowIfNull(line);
            tool = null;
            if (!line.TrimStart().StartsWith('{')) return "text";
            try
            {
                using (JsonDocument doc = JsonDocument.Parse(line))
                {
                    tool = Tool(doc.RootElement);
                    return ApiJson.GetString(doc.RootElement, "type") ?? "json";
                }
            }
            catch (JsonException)
            {
                return "text";
            }
        }

        /// <summary>
        /// Fill in the session, turns, tool calls and cost that the adapter did not read itself.
        /// </summary>
        internal static void Complete(HarnessOutput output, string standardOutput)
        {
            ArgumentNullException.ThrowIfNull(output);
            ArgumentNullException.ThrowIfNull(standardOutput);
            string all = standardOutput.Trim();
            int turns = 0;
            int calls = 0;
            bool events = false;
            if (!Read(all, output, ref turns, ref calls, ref events))
                foreach (string line in all.Split('\n')) Read(line.Trim(), output, ref turns, ref calls, ref events);
            if (turns > 0) output.Turns ??= turns;
            if (calls > 0 || (events && turns > 0)) output.ToolCalls ??= calls;
        }

        private static bool Read(string text, HarnessOutput output, ref int turns, ref int calls, ref bool events)
        {
            if (!text.StartsWith('{')) return false;
            try
            {
                using (JsonDocument doc = JsonDocument.Parse(text))
                {
                    JsonElement root = doc.RootElement;
                    string? type = ApiJson.GetString(root, "type");
                    foreach (string name in _SessionNames) output.SessionId ??= ApiJson.GetString(root, name);
                    if (type == "session") output.SessionId ??= ApiJson.GetString(root, "id");
                    long reported;
                    if (Number(root, "num_turns", out reported)) output.Turns ??= reported;
                    if (Number(ApiJson.Get(ApiJson.Get(root, "stats"), "tools"), "totalCalls", out reported)) output.ToolCalls ??= reported;
                    JsonElement cost = ApiJson.Get(root, "total_cost_usd");
                    decimal usd;
                    if (cost.ValueKind == JsonValueKind.Number && cost.TryGetDecimal(out usd)) output.CostUsd ??= usd;
                    if (type == null) return true;
                    events = true;
                    if (type == "turn.completed" || type == "turn_end" || type == "step_finish") turns++;
                    // Harnesses announce a call when it starts, when it ends or both; one of the two is counted.
                    if ((type == "item.completed" || type == "tool_execution_start" || type == "tool_use") && Tool(root) != null) calls++;
                    return true;
                }
            }
            catch (JsonException)
            {
                return false;
            }
        }

        private static bool Number(JsonElement element, string name, out long value)
        {
            value = 0;
            JsonElement number = ApiJson.Get(element, name);
            return number.ValueKind == JsonValueKind.Number && number.TryGetInt64(out value);
        }

        private static string? Tool(JsonElement root)
        {
            string? named = ApiJson.GetString(root, "toolName") ?? ApiJson.GetString(root, "tool_name") ?? ApiJson.GetString(root, "tool") ?? ApiJson.GetString(ApiJson.Get(root, "part"), "tool");
            if (named != null) return named;
            JsonElement item = ApiJson.Get(root, "item");
            string? kind = ApiJson.GetString(item, "type");
            if (kind == null || kind == "agent_message" || kind == "reasoning" || kind == "todo_list" || kind == "error") return null;
            return ApiJson.GetString(item, "tool") ?? kind;
        }
    }
}
