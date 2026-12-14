namespace Waffle.Reporting
{
    using System.Text.Json;
    using System.Text.Json.Serialization;

    /// <summary>
    /// Source-generated JSON serialization for reports: camelCase properties, enums as their names, indented,
    /// nulls written, comments and trailing commas accepted when reading.
    /// </summary>
    [JsonSourceGenerationOptions(
        PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
        WriteIndented = true,
        UseStringEnumConverter = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.Never,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        PropertyNameCaseInsensitive = true)]
    [JsonSerializable(typeof(EvaluationReport))]
    [JsonSerializable(typeof(string))]
    public partial class ReportJsonContext : JsonSerializerContext
    {
    }
}
