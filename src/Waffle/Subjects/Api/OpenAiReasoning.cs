namespace Waffle.Subjects.Api
{
    using System;
    using System.Text.Json;
    using System.Text.Json.Nodes;

    /// <summary>
    /// The reasoning of a Chat Completions message. Servers name the field differently, and read it only under their own name. A model that
    /// reasons before a tool call continues from that reasoning, so it goes back with the result of the tool, under the name it came with.
    /// </summary>
    internal static class OpenAiReasoning
    {
        private static readonly string[] _Fields = new string[] { "reasoning_content", "reasoning" };

        /// <summary>
        /// The field that holds the reasoning of a message.
        /// </summary>
        /// <param name="message">Message or delta of the server. Anything but an object has none.</param>
        /// <returns>Name, or null when no field holds text.</returns>
        internal static string? Field(JsonElement message)
        {
            foreach (string name in _Fields)
                if (!String.IsNullOrEmpty(ApiJson.GetString(message, name))) return name;
            return null;
        }

        /// <summary>
        /// What to keep of a message, for ChatMessage.ProviderContent.
        /// </summary>
        /// <param name="message">Message of the server. Anything but an object has nothing to keep.</param>
        /// <returns>JSON array with one object that holds the field, or null without reasoning.</returns>
        internal static string? Keep(JsonElement message)
        {
            string? name = Field(message);
            if (name == null) return null;
            JsonObject kept = new JsonObject();
            kept[name] = ApiJson.GetString(message, name);
            JsonArray ret = new JsonArray();
            ret.Add((JsonNode)kept);
            return ret.ToJsonString();
        }

        /// <summary>
        /// Put kept reasoning back on a message. Content of another provider, or none, changes nothing.
        /// </summary>
        /// <param name="kept">Result of Keep, or null.</param>
        /// <param name="message">Message to send. Not null.</param>
        /// <exception cref="ArgumentNullException">Message is null.</exception>
        internal static void Restore(string? kept, JsonObject message)
        {
            ArgumentNullException.ThrowIfNull(message);
            JsonArray items = new JsonArray();
            if (!ApiJson.AppendArray(kept, items) || items.Count != 1) return;
            foreach (string name in _Fields)
                if (items[0]![name] is JsonValue value && value.TryGetValue(out string? text) && !String.IsNullOrEmpty(text)) message[name] = text;
        }
    }
}
