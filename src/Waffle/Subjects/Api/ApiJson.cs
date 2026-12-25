namespace Waffle.Subjects.Api
{
    using System;
    using System.Text.Json;
    using System.Text.Json.Nodes;

    /// <summary>
    /// Small helpers for reading and building wire JSON without reflection, so API subjects stay AOT and trim clean.
    /// Thread safe (stateless).
    /// </summary>
    public static class ApiJson
    {
        /// <summary>
        /// Read a string property, or null when absent or not a string.
        /// </summary>
        /// <param name="element">Object element.</param>
        /// <param name="name">Property name.</param>
        /// <returns>Value or null.</returns>
        public static string? GetString(JsonElement element, string name)
        {
            ArgumentNullException.ThrowIfNull(name);
            JsonElement value;
            if (element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out value) && value.ValueKind == JsonValueKind.String)
                return value.GetString();
            return null;
        }

        /// <summary>
        /// Read an integer property, or 0 when absent or not a number.
        /// </summary>
        /// <param name="element">Object element.</param>
        /// <param name="name">Property name.</param>
        /// <returns>Value or 0.</returns>
        public static long GetLong(JsonElement element, string name)
        {
            ArgumentNullException.ThrowIfNull(name);
            JsonElement value;
            long ret;
            if (element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out value) && value.ValueKind == JsonValueKind.Number && value.TryGetInt64(out ret))
                return ret;
            return 0;
        }

        /// <summary>
        /// Read an integer property.
        /// </summary>
        /// <param name="element">Object.</param>
        /// <param name="name">Property name.</param>
        /// <returns>Value, or null when it is missing or not an integer.</returns>
        public static long? GetLongOrNull(JsonElement element, string name)
        {
            ArgumentNullException.ThrowIfNull(name);
            JsonElement value = Get(element, name);
            long ret;
            return value.ValueKind == JsonValueKind.Number && value.TryGetInt64(out ret) ? ret : (long?)null;
        }

        /// <summary>
        /// Get a child property of an object, or an undefined element.
        /// </summary>
        /// <param name="element">Object element.</param>
        /// <param name="name">Property name.</param>
        /// <returns>The property, or default when absent.</returns>
        public static JsonElement Get(JsonElement element, string name)
        {
            ArgumentNullException.ThrowIfNull(name);
            JsonElement value;
            if (element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out value)) return value;
            return default(JsonElement);
        }

        /// <summary>
        /// Parse JSON text into a node, or null when it is not valid JSON.
        /// </summary>
        /// <param name="json">JSON text.</param>
        /// <returns>Node or null.</returns>
        public static JsonNode? TryParse(string? json)
        {
            if (String.IsNullOrWhiteSpace(json)) return null;
            try
            {
                using (JsonDocument doc = JsonText.Parse(json)) return JsonText.Node(doc.RootElement);
            }
            catch (JsonException)
            {
                return null;
            }
        }

        /// <summary>
        /// Parse a JSON object, falling back to an empty object when the text is not a JSON object.
        /// </summary>
        /// <param name="json">JSON text.</param>
        /// <returns>Object node.</returns>
        public static JsonObject ObjectOrEmpty(string? json)
        {
            JsonNode? node = TryParse(json);
            if (node is JsonObject obj) return obj;
            return new JsonObject();
        }

        /// <summary>
        /// Append the objects of a JSON array unchanged.
        /// </summary>
        /// <param name="json">JSON array of objects, or null.</param>
        /// <param name="target">Array to append to. Not null.</param>
        /// <returns>False, with nothing appended, when the text is not a non-empty array of objects.</returns>
        public static bool AppendArray(string? json, JsonArray target)
        {
            ArgumentNullException.ThrowIfNull(target);
            if (String.IsNullOrEmpty(json) || TryParse(json) is not JsonArray items || items.Count < 1) return false;
            foreach (JsonNode? item in items)
                if (item is not JsonObject) return false;
            foreach (JsonNode? item in items) target.Add(item!.DeepClone());
            return true;
        }

        /// <summary>
        /// True when the text is a JSON object.
        /// </summary>
        /// <param name="json">JSON text.</param>
        /// <returns>True for a JSON object.</returns>
        public static bool IsObject(string? json)
        {
            return TryParse(json) is JsonObject;
        }

        /// <summary>
        /// A tool parameter schema node, defaulting to an empty object schema.
        /// </summary>
        /// <param name="schemaJson">Schema JSON.</param>
        /// <returns>Schema node.</returns>
        public static JsonObject Schema(string? schemaJson)
        {
            JsonNode? node = TryParse(schemaJson);
            if (node is JsonObject obj) return obj;
            JsonObject fallback = new JsonObject();
            fallback["type"] = "object";
            fallback["properties"] = new JsonObject();
            return fallback;
        }
    }
}
