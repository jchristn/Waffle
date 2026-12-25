namespace Waffle.Telemetry
{
    using System.Collections.Generic;
    using System.Text.Json.Serialization;
    using Waffle.Cases;

    /// <summary>
    /// Source-generated JSON serialization for telemetry records: camelCase properties, enums as their names, missing
    /// values left out.
    /// </summary>
    [JsonSourceGenerationOptions(
        PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        UseStringEnumConverter = true)]
    [JsonSerializable(typeof(TelemetryRecord))]
    [JsonSerializable(typeof(List<TelemetryRecord>))]
    [JsonSerializable(typeof(TelemetryStatus))]
    [JsonSerializable(typeof(TraceSummary))]
    [JsonSerializable(typeof(CheckSpec))]
    [JsonSerializable(typeof(string))]
    [JsonSerializable(typeof(List<string>))]
    public partial class TelemetryJsonContext : JsonSerializerContext
    {
    }
}
