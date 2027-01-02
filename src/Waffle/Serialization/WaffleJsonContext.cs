namespace Waffle.Serialization
{
    using System.Collections.Generic;
    using System.Text.Json;
    using System.Text.Json.Serialization;
    using Waffle.Cases;
    using Waffle.Execution;
    using Waffle.Suites;

    /// <summary>
    /// Source-generated JSON metadata for suite files, fixtures, phrase lists, cases and transcripts. camelCase,
    /// comments and trailing commas allowed when reading.
    /// </summary>
    [JsonSourceGenerationOptions(
        PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        UseStringEnumConverter = true)]
    [JsonSerializable(typeof(SuiteFile))]
    [JsonSerializable(typeof(SuiteChanges))]
    [JsonSerializable(typeof(CaseTemplate))]
    [JsonSerializable(typeof(TemplateCase))]
    [JsonSerializable(typeof(List<TemplateCase>))]
    [JsonSerializable(typeof(string))]
    [JsonSerializable(typeof(Dictionary<string, string>))]
    [JsonSerializable(typeof(Dictionary<string, List<string>>))]
    [JsonSerializable(typeof(CaseInstance))]
    [JsonSerializable(typeof(List<CaseInstance>))]
    [JsonSerializable(typeof(TrialTranscript))]
    [JsonSerializable(typeof(GraderSpec))]
    [JsonSerializable(typeof(List<GraderSpec>))]
    [JsonSerializable(typeof(ToolEnvironment))]
    [JsonSerializable(typeof(TurnBranch))]
    [JsonSerializable(typeof(List<ToolCallPlan>))]
    public partial class WaffleJsonContext : JsonSerializerContext
    {
    }
}
