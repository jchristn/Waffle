namespace Waffle.Telemetry
{
    using System.Collections.Generic;

    /// <summary>
    /// What happened to the telemetry of a run.
    /// </summary>
    public class TelemetryStatus
    {
        private long _Recorded = 0;
        private long _Delivered = 0;
        private long _DroppedRecords = 0;
        private long _DroppedContent = 0;
        private long _SpooledRecords = 0;
        private long _PeakSpoolBytes = 0;
        private long _SinkFailures = 0;
        private List<string> _Warnings = new List<string>();

        /// <summary>
        /// Whether every record and all captured content was delivered. Default true.
        /// </summary>
        public bool TelemetryComplete { get; set; } = true;

        /// <summary>
        /// Records made. Default 0, minimum 0; lower values become 0.
        /// </summary>
        public long Recorded
        {
            get { return _Recorded; }
            set { _Recorded = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Records the sink accepted. Default 0, minimum 0; lower values become 0.
        /// </summary>
        public long Delivered
        {
            get { return _Delivered; }
            set { _Delivered = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Records lost. Default 0, minimum 0; lower values become 0.
        /// </summary>
        public long DroppedRecords
        {
            get { return _DroppedRecords; }
            set { _DroppedRecords = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Records delivered without their content because storage could not keep up. Default 0, minimum 0; lower values
        /// become 0.
        /// </summary>
        public long DroppedContent
        {
            get { return _DroppedContent; }
            set { _DroppedContent = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Records that waited on disk. Default 0, minimum 0; lower values become 0.
        /// </summary>
        public long SpooledRecords
        {
            get { return _SpooledRecords; }
            set { _SpooledRecords = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Largest size of the files on disk. Default 0, minimum 0; lower values become 0.
        /// </summary>
        public long PeakSpoolBytes
        {
            get { return _PeakSpoolBytes; }
            set { _PeakSpoolBytes = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Failed deliveries, including those that worked when repeated. Default 0, minimum 0; lower values become 0.
        /// </summary>
        public long SinkFailures
        {
            get { return _SinkFailures; }
            set { _SinkFailures = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Warnings for the report, each once. Default empty. Null becomes empty.
        /// </summary>
        public List<string> Warnings
        {
            get { return _Warnings; }
            set { _Warnings = value ?? new List<string>(); }
        }
    }
}
