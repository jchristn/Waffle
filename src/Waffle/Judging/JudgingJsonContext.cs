namespace Waffle.Judging
{
    using System.Text.Json;
    using System.Text.Json.Serialization;

    /// <summary>
    /// Source-generated JSON serialization for calibration label files and results.
    /// </summary>
    [JsonSourceGenerationOptions(
        PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
        WriteIndented = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        PropertyNameCaseInsensitive = true)]
    [JsonSerializable(typeof(CalibrationLabelFile))]
    [JsonSerializable(typeof(JudgeCalibrationResult))]
    public partial class JudgingJsonContext : JsonSerializerContext
    {
    }
}
