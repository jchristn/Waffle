namespace Waffle.Cli.Profiles
{
    using System.Collections.Generic;
    using System.Text.Json.Serialization;
    using Waffle.Configuration;
    using Waffle.Judging;
    using Waffle.Subjects;

    /// <summary>
    /// Source-generated JSON serialization for CLI files.
    /// </summary>
    [JsonSourceGenerationOptions(WriteIndented = true, PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, ReadCommentHandling = System.Text.Json.JsonCommentHandling.Skip, AllowTrailingCommas = true)]
    [JsonSerializable(typeof(ProfileFile))]
    [JsonSerializable(typeof(CliSettings))]
    [JsonSerializable(typeof(SubjectSpec))]
    [JsonSerializable(typeof(JudgeCalibrationResult))]
    [JsonSerializable(typeof(List<string>))]
    [JsonSerializable(typeof(List<ResolvedSettingInfo>))]
    public partial class CliJsonContext : JsonSerializerContext
    {
    }
}
