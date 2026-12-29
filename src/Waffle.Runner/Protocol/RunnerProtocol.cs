namespace Waffle.Runner.Protocol
{
    using System;
    using System.Buffers;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Text;
    using System.Text.Json;
    using System.Text.Json.Serialization.Metadata;

    /// <summary>
    /// Runner protocol 1.0: names, limits, version rules, and reading and writing messages. See docs/RUNNER_PROTOCOL.md.
    /// Both ends use this class. Thread safe.
    /// </summary>
    public static class RunnerProtocol
    {
        /// <summary>
        /// Protocol version.
        /// </summary>
        public const string Version = "1.0";

        /// <summary>
        /// Path of the link, relative to the server address.
        /// </summary>
        public const string LinkPath = "api/v1/runners/connect";

        /// <summary>
        /// Path that exchanges a one-time token for a credential, relative to the server address.
        /// </summary>
        public const string EnrollmentPath = "api/v1/runner-enrollments/redeem";

        /// <summary>
        /// Largest message in either direction, in UTF-8 bytes: 2 MiB.
        /// </summary>
        public const int MaxMessageBytes = 2 * 1024 * 1024;

        /// <summary>
        /// Largest suitePart message, in UTF-8 bytes: 1 MiB.
        /// </summary>
        public const int MaxSuitePartBytes = 1024 * 1024;

        /// <summary>
        /// Most UTF-8 bytes of the suite files that are sent in parts for one run: 64 MiB.
        /// </summary>
        public const int MaxSuiteBytesPerRun = 64 * 1024 * 1024;

        /// <summary>
        /// Most suite files that are sent in parts for one run.
        /// </summary>
        public const int MaxSuiteFilesPerRun = 512;

        /// <summary>
        /// Highest sequence number of a message. There is room above it, so that counting on never overflows.
        /// </summary>
        public const long MaxSequence = Int64.MaxValue / 2;

        /// <summary>
        /// WebSocket close status for a revoked credential.
        /// </summary>
        public const int CloseCredentialRevoked = 4001;

        /// <summary>
        /// WebSocket close status when no handshake came in time.
        /// </summary>
        public const int CloseHandshakeTimeout = 4002;

        /// <summary>
        /// WebSocket close status when another link of the same runner took over.
        /// </summary>
        public const int CloseReplaced = 4003;

        private static readonly Dictionary<string, JsonTypeInfo> _Types = new Dictionary<string, JsonTypeInfo>(StringComparer.Ordinal)
        {
            { RunnerMessageTypes.HandshakeAck, RunnerJsonContext.Default.RunnerHandshakeAck },
            { RunnerMessageTypes.RunOffer, RunnerJsonContext.Default.RunnerRunOffer },
            { RunnerMessageTypes.SuitePart, RunnerJsonContext.Default.RunnerSuitePart },
            { RunnerMessageTypes.RunPause, RunnerJsonContext.Default.RunnerRunPause },
            { RunnerMessageTypes.RunResume, RunnerJsonContext.Default.RunnerRunResume },
            { RunnerMessageTypes.RunCancel, RunnerJsonContext.Default.RunnerRunCancel },
            { RunnerMessageTypes.SubjectTest, RunnerJsonContext.Default.RunnerSubjectTestRequest },
            { RunnerMessageTypes.ModelList, RunnerJsonContext.Default.RunnerModelListRequest },
            { RunnerMessageTypes.PackValidate, RunnerJsonContext.Default.RunnerPackValidateRequest },
            { RunnerMessageTypes.TelemetryAck, RunnerJsonContext.Default.RunnerTelemetryAck },
            { RunnerMessageTypes.HeartbeatAck, RunnerJsonContext.Default.RunnerHeartbeatAck },
            { RunnerMessageTypes.CredentialRevoked, RunnerJsonContext.Default.RunnerCredentialRevoked },
            { RunnerMessageTypes.Handshake, RunnerJsonContext.Default.RunnerHandshake },
            { RunnerMessageTypes.RunAccepted, RunnerJsonContext.Default.RunnerRunAccepted },
            { RunnerMessageTypes.RunRefused, RunnerJsonContext.Default.RunnerRunRefused },
            { RunnerMessageTypes.TelemetryBatch, RunnerJsonContext.Default.RunnerTelemetryBatch },
            { RunnerMessageTypes.RunState, RunnerJsonContext.Default.RunnerRunStateMessage },
            { RunnerMessageTypes.RunCompleted, RunnerJsonContext.Default.RunnerRunCompleted },
            { RunnerMessageTypes.SubjectTestResult, RunnerJsonContext.Default.RunnerSubjectTestResult },
            { RunnerMessageTypes.ModelListResult, RunnerJsonContext.Default.RunnerModelListResult },
            { RunnerMessageTypes.PackValidateResult, RunnerJsonContext.Default.RunnerPackValidateResult },
            { RunnerMessageTypes.Heartbeat, RunnerJsonContext.Default.RunnerHeartbeat },
            { RunnerMessageTypes.Error, RunnerJsonContext.Default.RunnerErrorMessage }
        };

        /// <summary>
        /// Write a message as JSON.
        /// </summary>
        /// <param name="message">Message. Not null.</param>
        /// <returns>JSON text.</returns>
        /// <exception cref="ArgumentNullException">Message is null.</exception>
        /// <exception cref="RunnerProtocolException">The message breaks a rule or is larger than MaxMessageBytes, or MaxSuitePartBytes for a suitePart.</exception>
        public static string Serialize(RunnerMessage message)
        {
            ArgumentNullException.ThrowIfNull(message);
            message.Validate();
            string json = JsonSerializer.Serialize(message, _Types[message.Type]);
            int max = message is RunnerSuitePart ? MaxSuitePartBytes : MaxMessageBytes;
            if (Encoding.UTF8.GetByteCount(json) > max)
                throw new RunnerProtocolException(RunnerErrorCodes.MessageTooLarge, "A " + message.Type + " message is larger than " + max.ToString(CultureInfo.InvariantCulture) + " bytes.");
            return json;
        }

        /// <summary>
        /// Bytes a value takes inside a message. Messages escape characters such as é and &lt;, so this can be six times the
        /// size of the text it came from.
        /// </summary>
        /// <param name="value">Value.</param>
        /// <returns>Bytes, 0 or more.</returns>
        public static long SizeOf(JsonElement value)
        {
            if (value.ValueKind == JsonValueKind.Undefined) return 0;
            ArrayBufferWriter<byte> buffer = new ArrayBufferWriter<byte>();
            using (Utf8JsonWriter writer = new Utf8JsonWriter(buffer)) value.WriteTo(writer);
            return buffer.WrittenCount;
        }

        /// <summary>
        /// Read a message. Unknown properties are ignored, so a newer minor version can add some.
        /// </summary>
        /// <param name="json">JSON text.</param>
        /// <returns>The message.</returns>
        /// <exception cref="RunnerProtocolException">The text is not a valid message (invalidMessage), has a type this version does not know (unknownType) or is too large (messageTooLarge).</exception>
        public static RunnerMessage Deserialize(string? json)
        {
            if (String.IsNullOrWhiteSpace(json)) throw new RunnerProtocolException(RunnerErrorCodes.InvalidMessage, "The message is empty.");
            int bytes = Encoding.UTF8.GetByteCount(json);
            if (bytes > MaxMessageBytes) throw new RunnerProtocolException(RunnerErrorCodes.MessageTooLarge, "The message is too large.");
            try
            {
                using (JsonDocument doc = JsonDocument.Parse(json))
                {
                    JsonElement type;
                    if (doc.RootElement.ValueKind != JsonValueKind.Object || !doc.RootElement.TryGetProperty("type", out type) || type.ValueKind != JsonValueKind.String)
                        throw new RunnerProtocolException(RunnerErrorCodes.InvalidMessage, "The message has no type.");
                    JsonTypeInfo? info;
                    if (!_Types.TryGetValue(type.GetString() ?? "", out info))
                        throw new RunnerProtocolException(RunnerErrorCodes.UnknownType, "The message type is unknown.");
                    RunnerMessage message = (RunnerMessage?)doc.RootElement.Deserialize(info)
                        ?? throw new RunnerProtocolException(RunnerErrorCodes.InvalidMessage, "The message is null.");
                    if (message is RunnerSuitePart && bytes > MaxSuitePartBytes) throw new RunnerProtocolException(RunnerErrorCodes.MessageTooLarge, "The part is too large.");
                    message.Validate();
                    return message;
                }
            }
            catch (Exception ex) when (ex is JsonException || ex is ArgumentException || ex is FormatException || ex is InvalidOperationException)
            {
                // Setters throw ArgumentException. The text names the property and never repeats a secret value.
                throw new RunnerProtocolException(RunnerErrorCodes.InvalidMessage, "The message is invalid: " + ex.Message, ex);
            }
        }

        /// <summary>
        /// Whether two protocol versions can work together: the major numbers are equal.
        /// </summary>
        /// <param name="ours">A version.</param>
        /// <param name="theirs">Another version, or null.</param>
        /// <returns>True when both can be read and their major numbers are equal.</returns>
        public static bool IsCompatible(string? ours, string? theirs)
        {
            int? a = Major(ours);
            return a != null && a == Major(theirs);
        }

        private static int? Major(string? version)
        {
            if (version == null) return null;
            string[] parts = version.Split('.');
            int major;
            int minor;
            if (parts.Length != 2 || !Int32.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out major)
                || !Int32.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out minor)) return null;
            return major;
        }
    }
}
