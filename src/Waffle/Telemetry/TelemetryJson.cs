namespace Waffle.Telemetry
{
    using System;
    using System.Text;
    using System.Text.Encodings.Web;
    using System.Text.Json;
    using Waffle.Exceptions;

    /// <summary>
    /// Reads and writes telemetry records as one line of JSON each. Thread safe (stateless).
    /// </summary>
    public static class TelemetryJson
    {
        // Quotes, angle brackets and other letters are not escaped beyond what JSON needs: traces are never put into a web
        // page as they are, and escaping would make them a good deal larger.
        internal static readonly TelemetryJsonContext Context = new TelemetryJsonContext(new JsonSerializerOptions(TelemetryJsonContext.Default.Options) { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping });

        /// <summary>
        /// A record as UTF-8 JSON without line breaks. The kind is the first property.
        /// </summary>
        /// <param name="record">Record. Not null.</param>
        /// <returns>JSON.</returns>
        /// <exception cref="ArgumentNullException">Record is null.</exception>
        public static byte[] Serialize(TelemetryRecord record)
        {
            ArgumentNullException.ThrowIfNull(record);
            return JsonSerializer.SerializeToUtf8Bytes(record, Context.TelemetryRecord);
        }

        /// <summary>
        /// A record as JSON text without line breaks.
        /// </summary>
        /// <param name="record">Record. Not null.</param>
        /// <returns>JSON.</returns>
        /// <exception cref="ArgumentNullException">Record is null.</exception>
        public static string ToText(TelemetryRecord record)
        {
            return Encoding.UTF8.GetString(Serialize(record));
        }

        /// <summary>
        /// Read a record.
        /// </summary>
        /// <param name="json">UTF-8 JSON.</param>
        /// <returns>Record, or null when the JSON is an object whose kind this version does not know.</returns>
        /// <exception cref="JsonException">The text is not a telemetry record.</exception>
        public static TelemetryRecord? Deserialize(ReadOnlySpan<byte> json)
        {
            try
            {
                return JsonSerializer.Deserialize(json, Context.TelemetryRecord) ?? throw new JsonException("The record is null.");
            }
            catch (Exception ex) when (ex is JsonException || ex is NotSupportedException || ex is ArgumentException || ex is InvalidOperationException || ex is WaffleConfigurationException)
            {
                string? kind = KindOf(json);
                if (kind != null && !Enum.TryParse<TelemetryRecordKindEnum>(kind, false, out _)) return null;
                throw new JsonException("This is not a telemetry record: " + ex.Message, ex);
            }
        }

        private static string? KindOf(ReadOnlySpan<byte> json)
        {
            try
            {
                using (JsonDocument doc = JsonDocument.Parse(json.ToArray()))
                {
                    JsonElement kind;
                    return doc.RootElement.ValueKind == JsonValueKind.Object && doc.RootElement.TryGetProperty("kind", out kind) && kind.ValueKind == JsonValueKind.String ? kind.GetString() : null;
                }
            }
            catch (Exception ex) when (ex is JsonException || ex is InvalidOperationException)
            {
                return null;
            }
        }
    }
}
