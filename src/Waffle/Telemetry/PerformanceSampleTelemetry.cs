namespace Waffle.Telemetry
{
    using System.Text.Json.Serialization;

    /// <summary>
    /// One measured request of a performance probe. It has every field of an attempt.
    /// Null means the value is missing, and Missing says why. Counts and times below zero become zero.
    /// </summary>
    public class PerformanceSampleTelemetry : AttemptTelemetry
    {
        private long? _Repetition = null;
        private long? _TargetInputTokens = null;
        private long? _ActualInputTokens = null;
        private long? _TargetOutputTokens = null;
        private long? _Concurrency = null;

        /// <inheritdoc />
        [JsonIgnore]
        public override TelemetryRecordKindEnum Kind
        {
            get { return TelemetryRecordKindEnum.PerformanceSample; }
        }

        /// <summary>
        /// Probe.
        /// </summary>
        public string? Probe { get; set; }

        /// <summary>
        /// Workload.
        /// </summary>
        public string? Workload { get; set; }

        /// <summary>
        /// Repetition, from 1.
        /// Minimum 0.
        /// </summary>
        public long? Repetition
        {
            get { return _Repetition; }
            set { _Repetition = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Whether the sample is a warm-up, which is left out of the statistics.
        /// </summary>
        public bool? Warmup { get; set; }

        /// <summary>
        /// Input size asked for.
        /// Minimum 0.
        /// </summary>
        public long? TargetInputTokens
        {
            get { return _TargetInputTokens; }
            set { _TargetInputTokens = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Input size sent.
        /// Minimum 0.
        /// </summary>
        public long? ActualInputTokens
        {
            get { return _ActualInputTokens; }
            set { _ActualInputTokens = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Output size asked for.
        /// Minimum 0.
        /// </summary>
        public long? TargetOutputTokens
        {
            get { return _TargetOutputTokens; }
            set { _TargetOutputTokens = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Requests sent at the same time.
        /// Minimum 0.
        /// </summary>
        public long? Concurrency
        {
            get { return _Concurrency; }
            set { _Concurrency = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Whether the concurrency limiter kept other work off the host while the sample was taken. False when it was asked to and
        /// could not, so the times may include waiting for other work. Null without a limiter, or when it does not tell.
        /// </summary>
        public bool? Exclusive { get; set; }
    }
}
