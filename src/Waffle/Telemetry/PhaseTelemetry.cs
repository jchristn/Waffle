namespace Waffle.Telemetry
{
    using System.Collections.Generic;
    using System.Text.Json.Serialization;

    /// <summary>
    /// One step of a run.
    /// Null means the value is missing, and Missing says why. Counts and times below zero become zero.
    /// </summary>
    public class PhaseTelemetry : TelemetryRecord
    {
        private TelemetryPhaseEnum? _Phase = null;
        private double? _QueuedMs = null;
        private double? _ActiveMs = null;
        private long? _ItemsPlanned = null;
        private long? _ItemsCompleted = null;
        private long? _ItemsFailed = null;
        private long? _ItemsSkipped = null;

        /// <inheritdoc />
        [JsonIgnore]
        public override TelemetryRecordKindEnum Kind
        {
            get { return TelemetryRecordKindEnum.Phase; }
        }

        /// <summary>
        /// Which step.
        /// </summary>
        public TelemetryPhaseEnum? Phase
        {
            get { return _Phase; }
            set { _Phase = value == null ? null : Guard.Defined(value.Value); }
        }

        /// <summary>
        /// Time work of this phase spent waiting for a place.
        /// Minimum 0.
        /// </summary>
        public double? QueuedMs
        {
            get { return _QueuedMs; }
            set { _QueuedMs = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Time the phase was working.
        /// Minimum 0.
        /// </summary>
        public double? ActiveMs
        {
            get { return _ActiveMs; }
            set { _ActiveMs = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Items to process, for example cases or trials.
        /// Minimum 0.
        /// </summary>
        public long? ItemsPlanned
        {
            get { return _ItemsPlanned; }
            set { _ItemsPlanned = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Items processed.
        /// Minimum 0.
        /// </summary>
        public long? ItemsCompleted
        {
            get { return _ItemsCompleted; }
            set { _ItemsCompleted = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Items that failed.
        /// Minimum 0.
        /// </summary>
        public long? ItemsFailed
        {
            get { return _ItemsFailed; }
            set { _ItemsFailed = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Items left out.
        /// Minimum 0.
        /// </summary>
        public long? ItemsSkipped
        {
            get { return _ItemsSkipped; }
            set { _ItemsSkipped = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Names of the limits the phase reached.
        /// </summary>
        public List<string>? LimitsReached { get; set; }
    }
}
