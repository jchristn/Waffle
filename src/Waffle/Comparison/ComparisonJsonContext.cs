namespace Waffle.Comparison
{
    using System.Text.Json;
    using System.Text.Json.Serialization;

    /// <summary>
    /// Source-generated JSON serialization for comparison reports (camelCase, indented).
    /// </summary>
    [JsonSourceGenerationOptions(
        PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
        WriteIndented = true,
        UseStringEnumConverter = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        PropertyNameCaseInsensitive = true)]
    [JsonSerializable(typeof(ComparisonReport))]
    public partial class ComparisonJsonContext : JsonSerializerContext
    {
    }
}
