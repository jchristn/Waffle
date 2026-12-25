namespace Waffle.Packs
{
    using System.Text.Json;
    using System.Text.Json.Serialization;

    /// <summary>
    /// Source-generated JSON metadata for pack results: camelCase, indented, comments and trailing commas accepted.
    /// </summary>
    [JsonSourceGenerationOptions(
        PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
        WriteIndented = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true)]
    [JsonSerializable(typeof(PackEvaluation))]
    [JsonSerializable(typeof(PackValidationResult))]
    [JsonSerializable(typeof(PackConversionResult))]
    [JsonSerializable(typeof(TaskResult))]
    [JsonSerializable(typeof(PackGrader))]
    public partial class PackJsonContext : JsonSerializerContext
    {
    }
}
