namespace Waffle.Runner.Execution
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Text.Json;
    using System.Text.Json.Nodes;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Runner.Protocol;
    using Waffle.Telemetry;

    /// <summary>
    /// Sends the telemetry of the library to the server, one record of kind telemetry for each. The data of the record is the
    /// telemetry record as the catalog describes it, whose own kind says what it is. A batch that is written again after a
    /// failure is not sent twice. Thread safe.
    /// </summary>
    public class RunnerTelemetrySink : ITelemetrySink
    {
        /// <summary>
        /// Kind of the records on the link.
        /// </summary>
        public const string RecordKind = "telemetry";

        private readonly IRunnerRecordWriter _Records;
        private readonly string _Prefix;

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="records">Receives the records. Not null.</param>
        /// <param name="attempt">Attempt of the run, 1 to 1000000. Records of different attempts are different records.</param>
        /// <exception cref="ArgumentNullException">Records is null.</exception>
        /// <exception cref="ArgumentOutOfRangeException">Attempt is out of range.</exception>
        public RunnerTelemetrySink(IRunnerRecordWriter records, int attempt)
        {
            _Records = RunnerGuard.NotNull(records, nameof(records));
            _Prefix = RunnerGuard.Range(attempt, 1, 1000000, nameof(attempt)).ToString(CultureInfo.InvariantCulture) + ":telemetry:";
        }

        /// <inheritdoc />
        public Task WriteAsync(IReadOnlyList<TelemetryRecord> records, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(records);
            foreach (TelemetryRecord record in records)
            {
                token.ThrowIfCancellationRequested();
                if (record == null) throw new ArgumentException("A record is null.", nameof(records));
                string json = TelemetryJson.ToText(record);
                string? without = WithoutContent(record.Kind, json);
                if (record.Id.Length < 1) _Records.Write(RecordKind, json, without);
                // A record is written when its work starts and again, with the same id, when it ends.
                else _Records.WriteOnce(_Prefix + (record.Status == TelemetryStatusEnum.Running ? "open:" : "") + record.Id, RecordKind, json, without);
            }
            return Task.CompletedTask;
        }

        /// <inheritdoc />
        public Task CompleteAsync(CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            // The runner writes what is left before it ends the run.
            return Task.CompletedTask;
        }

        /// <summary>
        /// Remove the fields that the catalog marks as content and the texts of errors and events, and say so in the list of missing fields.
        /// </summary>
        /// <param name="kind">Kind of the record.</param>
        /// <param name="json">Record. Not null.</param>
        /// <returns>The record without content, or null when it has none.</returns>
        /// <exception cref="ArgumentNullException">Json is null.</exception>
        public static string? WithoutContent(TelemetryRecordKindEnum kind, string json)
        {
            RunnerGuard.Defined(kind, nameof(kind));
            ArgumentNullException.ThrowIfNull(json);
            JsonObject record = JsonNode.Parse(json, null, new JsonDocumentOptions { MaxDepth = 256 })!.AsObject();
            JsonObject? missing = record["missing"] as JsonObject;
            bool changed = false;
            foreach (TelemetryField field in TelemetryCatalog.Fields(kind))
            {
                // An error or an event can repeat what an endpoint, a harness or a judge said, and that can quote a prompt.
                bool quotes = field.Name == "error" || (kind == TelemetryRecordKindEnum.Event && field.Name == "message");
                if ((field.Sensitivity != TelemetrySensitivityEnum.Content && !quotes) || !record.ContainsKey(field.Name)) continue;
                bool had = record[field.Name] != null;
                record.Remove(field.Name);
                changed = true;
                if (!had) continue;
                if (missing == null) record["missing"] = missing = new JsonObject();
                missing[field.Name] = nameof(TelemetryMissingEnum.CaptureDisabled);
            }
            return changed ? record.ToJsonString() : null;
        }
    }
}
