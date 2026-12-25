namespace Waffle.Telemetry
{
    using System;

    /// <summary>
    /// A record on its way to the sink.
    /// </summary>
    internal sealed class TelemetryItem
    {
        internal TelemetryRecord Record { get; }

        internal TelemetryPolicy Policy { get; }

        internal bool FailedTrial { get; }

        internal long ContentBytes { get; }

        internal TelemetryItem(TelemetryRecord record, TelemetryPolicy policy, bool failedTrial, long contentBytes)
        {
            ArgumentNullException.ThrowIfNull(record);
            ArgumentNullException.ThrowIfNull(policy);
            Record = record;
            Policy = policy;
            FailedTrial = failedTrial;
            ContentBytes = Guard.AtLeastZero(contentBytes);
        }
    }
}
