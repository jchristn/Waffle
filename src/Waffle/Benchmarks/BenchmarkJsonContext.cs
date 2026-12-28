namespace Waffle.Benchmarks
{
    using System.Text.Json;
    using System.Text.Json.Serialization;

    /// <summary>
    /// Source-generated JSON serialization for benchmark results, in the same style as reports.
    /// </summary>
    [JsonSourceGenerationOptions(
        PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
        WriteIndented = true,
        UseStringEnumConverter = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.Never,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        PropertyNameCaseInsensitive = true)]
    [JsonSerializable(typeof(BenchmarkResult))]
    [JsonSerializable(typeof(BenchmarkSettings))]
    [JsonSerializable(typeof(BenchmarkItemResult))]
    [JsonSerializable(typeof(System.Collections.Generic.List<BenchmarkComparison>))]
    [JsonSerializable(typeof(System.Collections.Generic.List<string>))]
    [JsonSerializable(typeof(AgreementResult))]
    public partial class BenchmarkJsonContext : JsonSerializerContext
    {
    }
}
