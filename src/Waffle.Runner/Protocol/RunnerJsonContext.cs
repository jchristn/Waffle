namespace Waffle.Runner.Protocol
{
    using System.Text.Json;
    using System.Text.Json.Serialization;

    /// <summary>
    /// Source-generated JSON for every message of the runner protocol. Prefer RunnerProtocol, which also checks messages.
    /// </summary>
    [JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
    [JsonSerializable(typeof(RunnerHandshakeAck))]
    [JsonSerializable(typeof(RunnerRunOffer))]
    [JsonSerializable(typeof(RunnerSuitePart))]
    [JsonSerializable(typeof(RunnerRunPause))]
    [JsonSerializable(typeof(RunnerRunResume))]
    [JsonSerializable(typeof(RunnerRunCancel))]
    [JsonSerializable(typeof(RunnerSubjectTestRequest))]
    [JsonSerializable(typeof(RunnerModelListRequest))]
    [JsonSerializable(typeof(RunnerPackValidateRequest))]
    [JsonSerializable(typeof(RunnerTelemetryAck))]
    [JsonSerializable(typeof(RunnerHeartbeatAck))]
    [JsonSerializable(typeof(RunnerCredentialRevoked))]
    [JsonSerializable(typeof(RunnerHandshake))]
    [JsonSerializable(typeof(RunnerRunAccepted))]
    [JsonSerializable(typeof(RunnerRunRefused))]
    [JsonSerializable(typeof(RunnerTelemetryBatch))]
    [JsonSerializable(typeof(RunnerRunStateMessage))]
    [JsonSerializable(typeof(RunnerRunCompleted))]
    [JsonSerializable(typeof(RunnerSubjectTestResult))]
    [JsonSerializable(typeof(RunnerModelListResult))]
    [JsonSerializable(typeof(RunnerPackValidateResult))]
    [JsonSerializable(typeof(RunnerHeartbeat))]
    [JsonSerializable(typeof(RunnerErrorMessage))]
    [JsonSerializable(typeof(RunnerEnrollmentRequest))]
    [JsonSerializable(typeof(RunnerEnrollmentResponse))]
    [JsonSerializable(typeof(RunnerEnrollmentError))]
    [JsonSerializable(typeof(JsonElement))]
    public partial class RunnerJsonContext : JsonSerializerContext
    {
    }
}
