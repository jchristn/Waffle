namespace Waffle.Ranking
{
    using System.Collections.Generic;
    using System.Text.Json;
    using System.Text.Json.Serialization;

    /// <summary>
    /// Source-generated JSON serialization for rankings and the quality of tests (camelCase, indented).
    /// </summary>
    [JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, WriteIndented = true)]
    [JsonSerializable(typeof(RankingResult))]
    [JsonSerializable(typeof(List<TestQualityRow>))]
    public partial class RankingJsonContext : JsonSerializerContext
    {
    }
}
