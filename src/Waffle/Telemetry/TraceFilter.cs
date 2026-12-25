namespace Waffle.Telemetry
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// Selects records of a trace. A record must meet every condition that is set; an empty list sets none.
    /// </summary>
    public class TraceFilter
    {
        private List<TelemetryRecordKindEnum> _Kinds = new List<TelemetryRecordKindEnum>();
        private List<TelemetryStatusEnum> _Statuses = new List<TelemetryStatusEnum>();
        private List<string> _Dimensions = new List<string>();
        private int? _Trial = null;

        /// <summary>
        /// Kinds to keep. Default empty, meaning all. Null becomes empty.
        /// </summary>
        public List<TelemetryRecordKindEnum> Kinds
        {
            get { return _Kinds; }
            set { _Kinds = value ?? new List<TelemetryRecordKindEnum>(); }
        }

        /// <summary>
        /// Statuses to keep. Default empty, meaning all. Null becomes empty.
        /// </summary>
        public List<TelemetryStatusEnum> Statuses
        {
            get { return _Statuses; }
            set { _Statuses = value ?? new List<TelemetryStatusEnum>(); }
        }

        /// <summary>
        /// Dimensions to keep. Records that belong to no case are left out. Default empty, meaning all. Null becomes empty.
        /// </summary>
        public List<string> Dimensions
        {
            get { return _Dimensions; }
            set { _Dimensions = value ?? new List<string>(); }
        }

        /// <summary>
        /// Text the case id must contain, ignoring case, or null for every record.
        /// </summary>
        public string? CaseId { get; set; } = null;

        /// <summary>
        /// Trial, or null for all. Default null, minimum 1.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">Value is below 1.</exception>
        public int? Trial
        {
            get { return _Trial; }
            set { _Trial = value == null ? null : Guard.Range(value.Value, 1, Int32.MaxValue, nameof(Trial)); }
        }

        /// <summary>
        /// Id of a record that is kept with everything below it, or null.
        /// </summary>
        public string? Below { get; set; } = null;

        /// <summary>
        /// Keep only work that failed, had an error, timed out, was canceled or was interrupted. Default false.
        /// </summary>
        public bool FailedOnly { get; set; } = false;

        /// <summary>
        /// Whether a record is selected.
        /// </summary>
        /// <param name="record">Record. Not null.</param>
        /// <param name="dimension">Dimension of the record's case, or null.</param>
        /// <returns>True when it meets every condition.</returns>
        /// <exception cref="ArgumentNullException">Record is null.</exception>
        public bool Matches(TelemetryRecord record, string? dimension)
        {
            ArgumentNullException.ThrowIfNull(record);
            if (_Kinds.Count > 0 && !_Kinds.Contains(record.Kind)) return false;
            if (_Statuses.Count > 0 && !_Statuses.Contains(record.Status)) return false;
            if (_Dimensions.Count > 0 && (dimension == null || !_Dimensions.Exists(d => String.Equals(d, dimension, StringComparison.OrdinalIgnoreCase)))) return false;
            if (!String.IsNullOrEmpty(CaseId) && (record.CaseId == null || !record.CaseId.Contains(CaseId, StringComparison.OrdinalIgnoreCase))) return false;
            if (_Trial != null && record.Trial != _Trial) return false;
            if (!String.IsNullOrEmpty(Below) && record.Id != Below && record.RunId != Below && !record.Id.StartsWith(Below + "/", StringComparison.Ordinal)) return false;
            if (FailedOnly && !IsFailure(record.Status)) return false;
            return true;
        }

        private static bool IsFailure(TelemetryStatusEnum status)
        {
            return status == TelemetryStatusEnum.Failed || status == TelemetryStatusEnum.Error || status == TelemetryStatusEnum.TimedOut || status == TelemetryStatusEnum.Canceled || status == TelemetryStatusEnum.Interrupted;
        }
    }
}
