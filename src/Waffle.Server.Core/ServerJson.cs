namespace Waffle.Server.Core
{
    using System;
    using System.Text.Encodings.Web;
    using System.Text.Json;
    using System.Text.Json.Serialization;

    /// <summary>
    /// JSON as the server reads and writes it: camel case names and enumeration values, nulls written. Thread safe.
    /// </summary>
    public static class ServerJson
    {
        /// <summary>
        /// Serializer options. Read only.
        /// </summary>
        public static JsonSerializerOptions Options { get; } = Create();

        /// <summary>
        /// Serialize a value.
        /// </summary>
        /// <typeparam name="T">Type.</typeparam>
        /// <param name="value">Value.</param>
        /// <returns>JSON.</returns>
        public static string Serialize<T>(T value)
        {
            return JsonSerializer.Serialize(value, Options);
        }

        /// <summary>
        /// Serialize a value to a JSON element.
        /// </summary>
        /// <typeparam name="T">Type.</typeparam>
        /// <param name="value">Value.</param>
        /// <returns>JSON element.</returns>
        public static JsonElement ToElement<T>(T value)
        {
            return JsonSerializer.SerializeToElement(value, Options);
        }

        /// <summary>
        /// Deserialize JSON.
        /// </summary>
        /// <typeparam name="T">Type.</typeparam>
        /// <param name="json">JSON.</param>
        /// <returns>Value.</returns>
        /// <exception cref="JsonException">The text is not JSON for this type, or it is <c>null</c>.</exception>
        public static T Deserialize<T>(string json) where T : class
        {
            ArgumentNullException.ThrowIfNull(json);
            return JsonSerializer.Deserialize<T>(json, Options) ?? throw new JsonException("The value must not be null.");
        }

        /// <summary>
        /// The text an enumeration value has in JSON and in the database.
        /// </summary>
        /// <param name="value">Value.</param>
        /// <returns>Camel case text.</returns>
        public static string EnumText(Enum value)
        {
            ArgumentNullException.ThrowIfNull(value);
            return JsonNamingPolicy.CamelCase.ConvertName(value.ToString());
        }

        private static JsonSerializerOptions Create()
        {
            JsonSerializerOptions ret = new JsonSerializerOptions(JsonSerializerDefaults.Web)
            {
                Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
                NumberHandling = JsonNumberHandling.Strict,
                MaxDepth = 64
            };
            ret.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, false));
            ret.MakeReadOnly(true);
            return ret;
        }
    }
}
