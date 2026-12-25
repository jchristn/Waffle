namespace Waffle.Telemetry
{
    using System;

    /// <summary>
    /// A record on its way to the sink.
    /// </summary>
    internal sealed class TelemetryItem
    {
        internal TelemetryRecord Record { get; }

        internal bool FailedTrial { get; }

        internal long ContentBytes { get; }

        internal TelemetryItem(TelemetryRecord record, bool failedTrial, long contentBytes)
        {
            ArgumentNullException.ThrowIfNull(record);
            Record = record;
            FailedTrial = failedTrial;
            ContentBytes = Guard.AtLeastZero(contentBytes);
        }
    }
}
