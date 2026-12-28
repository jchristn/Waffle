namespace Waffle.Benchmarks
{
    using System;
    using System.Collections.Generic;
    using System.Text.Json;
    using Waffle.Exceptions;

    /// <summary>
    /// Reads and writes benchmark results. Thread safe (stateless).
    /// </summary>
    public static class BenchmarkJson
    {
        /// <summary>
        /// Write a result.
        /// </summary>
        /// <param name="result">Result. Not null.</param>
        /// <returns>Indented JSON.</returns>
        public static string Serialize(BenchmarkResult result)
        {
            ArgumentNullException.ThrowIfNull(result);
            return JsonSerializer.Serialize(result, BenchmarkJsonContext.Default.BenchmarkResult);
        }

        /// <summary>
        /// Write comparisons.
        /// </summary>
        /// <param name="comparisons">Comparisons. Not null.</param>
        /// <returns>Indented JSON.</returns>
        public static string Serialize(List<BenchmarkComparison> comparisons)
        {
            Guard.NoNulls(comparisons, nameof(comparisons));
            return JsonSerializer.Serialize(comparisons, BenchmarkJsonContext.Default.ListBenchmarkComparison);
        }

        /// <summary>
        /// Whether a text is a benchmark result, and not a report or something else.
        /// </summary>
        /// <param name="json">Text. Not null.</param>
        /// <returns>True for an object that names a benchmark and has items.</returns>
        public static bool IsResult(string json)
        {
            ArgumentNullException.ThrowIfNull(json);
            try
            {
                using (JsonDocument doc = JsonText.Parse(json, new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip }))
                    return doc.RootElement.ValueKind == JsonValueKind.Object && doc.RootElement.TryGetProperty("benchmark", out _) && doc.RootElement.TryGetProperty("items", out _);
            }
            catch (JsonException)
            {
                return false;
            }
        }

        /// <summary>
        /// Read a result.
        /// </summary>
        /// <param name="json">JSON. Not null.</param>
        /// <returns>Result.</returns>
        /// <exception cref="ReportFormatException">The text is not a benchmark result.</exception>
        public static BenchmarkResult Deserialize(string json)
        {
            ArgumentNullException.ThrowIfNull(json);
            try
            {
                using (JsonDocument doc = JsonText.Parse(json, new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip }))
                {
                    JsonElement version;
                    if (doc.RootElement.ValueKind != JsonValueKind.Object || !doc.RootElement.TryGetProperty("benchmark", out _)
                        || !doc.RootElement.TryGetProperty("schemaVersion", out version) || version.ValueKind != JsonValueKind.String)
                        throw new ReportFormatException("This is not a Waffle benchmark result: it has no schemaVersion or benchmark.");
                    if (!version.GetString()!.StartsWith("1.", StringComparison.Ordinal)) throw new ReportFormatException("Unsupported benchmark schema version '" + version.GetString() + "'; expected 1.x.");
                }
                return JsonSerializer.Deserialize(json, BenchmarkJsonContext.Default.BenchmarkResult) ?? throw new ReportFormatException("The benchmark result is null.");
            }
            catch (JsonException ex)
            {
                throw new ReportFormatException("The benchmark result is not valid JSON: " + ex.Message, ex);
            }
            catch (Exception ex) when (ex is ArgumentException || ex is WaffleConfigurationException)
            {
                throw new ReportFormatException("The benchmark result holds an invalid value: " + ex.Message, ex);
            }
        }
    }
}
