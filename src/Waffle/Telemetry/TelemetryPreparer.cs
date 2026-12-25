namespace Waffle.Telemetry
{
    using System;
    using System.Collections.Generic;
    using System.Security.Cryptography;
    using System.Text;

    /// <summary>
    /// Makes a record ready to leave the process: removes what the capture settings exclude, replaces secret values, adds
    /// sizes and hashes of content, and gives every missing value a reason. Thread safe (immutable).
    /// </summary>
    internal sealed class TelemetryPreparer
    {
        private readonly TelemetryOptions _Options;
        private readonly TelemetryRedactor _Redactor;

        internal TelemetryPreparer(TelemetryOptions options)
        {
            ArgumentNullException.ThrowIfNull(options);
            _Options = options;
            _Redactor = new TelemetryRedactor(options.SecretValues);
            RunPolicy = new TelemetryPolicy(options.Level, options.CaptureContent, options.Transcripts);
        }

        internal TelemetryPolicy RunPolicy { get; }

        /// <summary>
        /// Whether the settings keep any of the content a record has.
        /// </summary>
        internal static bool KeepsContent(TelemetryRecord record, TelemetryPolicy policy, bool failedTrial)
        {
            foreach (TelemetryAccessor a in TelemetryAccess.Contents(record.Kind))
                if (a.Get(record) != null && policy.WhyNoContent(a.Field, failedTrial) == null) return true;
            return false;
        }

        internal string Redact(string? text)
        {
            return _Redactor.Redact(text);
        }

        internal string RedactId(string? id)
        {
            return _Redactor.RedactId(id);
        }

        /// <summary>
        /// Prepare a record.
        /// </summary>
        /// <param name="record">Record, changed in place.</param>
        /// <param name="policy">What to keep.</param>
        /// <param name="failedTrial">Whether it belongs to a trial that did not pass.</param>
        internal void Prepare(TelemetryRecord record, TelemetryPolicy policy, bool failedTrial)
        {
            _Redactor.Redact(record);
            bool running = record.Status == TelemetryStatusEnum.Running;
            foreach (TelemetryAccessor a in TelemetryAccess.Specific(record.Kind))
            {
                TelemetryField f = a.Field;
                object? v = a.Get(record);
                if (v == null)
                {
                    if (running) continue;
                    if (record.Missing == null || !record.Missing.ContainsKey(f.Name)) record.SetMissing(TelemetryMissingEnum.NotRecorded, f.Name);
                    continue;
                }
                TelemetryMissingEnum? remove = null;
                if (f.Sensitivity == TelemetrySensitivityEnum.Content)
                {
                    if (running)
                    {
                        a.Set(record, null);
                        continue;
                    }
                    Describe(record, f.Name, v);
                    remove = policy.WhyNoContent(f, failedTrial);
                }
                else if (f.Level > policy.Level) remove = TelemetryMissingEnum.CaptureLevel;
                else if (f.Sensitivity == TelemetrySensitivityEnum.Endpoint && _Options.RedactEndpoint) remove = TelemetryMissingEnum.Redacted;
                if (remove != null)
                {
                    a.Set(record, null);
                    if (!running) record.SetMissing(remove.Value, f.Name);
                    record.Origins?.Remove(f.Name);
                }
                else record.Missing?.Remove(f.Name);
            }
            if (!running && record.DurationMs == null && (record.Missing == null || !record.Missing.ContainsKey("durationMs")))
                record.SetMissing(record.Kind == TelemetryRecordKindEnum.Event || record.Kind == TelemetryRecordKindEnum.HarnessEvent ? TelemetryMissingEnum.NotApplicable : TelemetryMissingEnum.NotRecorded, "durationMs");
            if (record.Missing != null && record.Missing.Count == 0) record.Missing = null;
            if (record.Origins != null && record.Origins.Count == 0) record.Origins = null;
        }

        private static void Describe(TelemetryRecord record, string field, object value)
        {
            string text = value is List<string> list ? String.Concat(list.ConvertAll(i => i + "\n")) : (string)value;
            byte[] bytes = Encoding.UTF8.GetBytes(text);
            record.Content ??= new Dictionary<string, TelemetryContent>(StringComparer.Ordinal);
            record.Content[field] = new TelemetryContent { Bytes = bytes.Length, Sha256 = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant() };
        }
    }
}
