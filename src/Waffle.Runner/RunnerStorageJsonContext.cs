namespace Waffle.Runner
{
    using System.Collections.Generic;
    using System.Text.Json.Serialization;
    using Waffle.Runner.Agent;
    using Waffle.Runner.Enrollment;
    using Waffle.Runner.Execution;
    using Waffle.Runner.Policy;

    /// <summary>
    /// Source-generated JSON for the files of the runner.
    /// </summary>
    [JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull, WriteIndented = true)]
    [JsonSerializable(typeof(RunnerCredential))]
    [JsonSerializable(typeof(RunnerPolicy))]
    [JsonSerializable(typeof(RunnerRunFile))]
    [JsonSerializable(typeof(RunnerKeptFile))]
    [JsonSerializable(typeof(RunnerStatus))]
    [JsonSerializable(typeof(List<RunnerProcessEntry>))]
    [JsonSerializable(typeof(List<RunnerFinishedLease>))]
    internal partial class RunnerStorageJsonContext : JsonSerializerContext
    {
    }
}
