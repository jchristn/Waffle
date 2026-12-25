namespace Waffle.Performance
{
    using System.Text.Json;
    using System.Text.Json.Serialization;

    /// <summary>
    /// Source-generated JSON serialization for performance results, in the same style as reports.
    /// </summary>
    [JsonSourceGenerationOptions(
        PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
        WriteIndented = true,
        UseStringEnumConverter = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.Never,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        PropertyNameCaseInsensitive = true)]
    [JsonSerializable(typeof(PerformanceResult))]
    public partial class PerformanceJsonContext : JsonSerializerContext
    {
    }
}
