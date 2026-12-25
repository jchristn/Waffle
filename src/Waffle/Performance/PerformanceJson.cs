namespace Waffle.Performance
{
    using System;
    using System.Text.Json;
    using Waffle.Exceptions;

    /// <summary>
    /// Writes and reads performance results as JSON. Thread safe (stateless).
    /// </summary>
    public static class PerformanceJson
    {
        /// <summary>
        /// Serialize a result, indented.
        /// </summary>
        /// <param name="result">Result. Not null.</param>
        /// <returns>JSON.</returns>
        public static string Serialize(PerformanceResult result)
        {
            ArgumentNullException.ThrowIfNull(result);
            return JsonSerializer.Serialize(result, PerformanceJsonContext.Default.PerformanceResult);
        }

        /// <summary>
        /// Parse a result.
        /// </summary>
        /// <param name="json">JSON. Not null.</param>
        /// <returns>Result.</returns>
        /// <exception cref="ReportFormatException">Not a performance result, or a schema version other than 1.x.</exception>
        public static PerformanceResult Deserialize(string json)
        {
            ArgumentNullException.ThrowIfNull(json);
            PerformanceResult? result;
            try
            {
                using (JsonDocument doc = JsonDocument.Parse(json, new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip }))
                {
                    JsonElement version;
                    if (doc.RootElement.ValueKind != JsonValueKind.Object || !doc.RootElement.TryGetProperty("workloads", out _)
                        || !doc.RootElement.TryGetProperty("schemaVersion", out version) || version.ValueKind != JsonValueKind.String)
                        throw new ReportFormatException("This is not a Waffle performance result: it has no schemaVersion or workloads.");
                    if (!version.GetString()!.StartsWith("1.", StringComparison.Ordinal))
                        throw new ReportFormatException("Unsupported performance schema version '" + version.GetString() + "'; expected 1.x.");
                }
                result = JsonSerializer.Deserialize(json, PerformanceJsonContext.Default.PerformanceResult);
            }
            catch (JsonException ex)
            {
                throw new ReportFormatException("The performance result is not valid JSON: " + ex.Message, ex);
            }
            catch (Exception ex) when (ex is ArgumentException || ex is WaffleConfigurationException)
            {
                throw new ReportFormatException("The performance result holds an invalid value: " + ex.Message, ex);
            }
            return result ?? throw new ReportFormatException("The performance result is null.");
        }
    }
}
