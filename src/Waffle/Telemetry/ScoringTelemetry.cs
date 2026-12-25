namespace Waffle.Telemetry
{
    using System.Collections.Generic;
    using System.Text.Json.Serialization;
    using Waffle.Reporting;

    /// <summary>
    /// How one score was reached: the whole run, a dimension or a sub-dimension.
    /// Null means the value is missing, and Missing says why. Counts and times below zero become zero.
    /// </summary>
    public class ScoringTelemetry : TelemetryRecord
    {
        private double? _Score = null;
        private double? _Weight = null;
        private double? _Low = null;
        private double? _High = null;
        private double? _HalfWidth = null;
        private long? _Cases = null;
        private long? _Trials = null;
        private long? _ErrorTrials = null;
        private long? _NotApplicable = null;
        private long? _DeterministicChecks = null;
        private long? _JudgedChecks = null;
        private double? _TrapScore = null;
        private double? _ControlScore = null;
        private ConfidenceLabelEnum? _Confidence = null;

        /// <inheritdoc />
        [JsonIgnore]
        public override TelemetryRecordKindEnum Kind
        {
            get { return TelemetryRecordKindEnum.Scoring; }
        }

        /// <summary>
        /// overall, dimension or subDimension.
        /// </summary>
        public string? Scope { get; set; }

        /// <summary>
        /// Id of the dimension or sub-dimension.
        /// </summary>
        public string? Target { get; set; }

        /// <summary>
        /// Score.
        /// Minimum 0, maximum 1.
        /// </summary>
        public double? Score
        {
            get { return _Score; }
            set { _Score = Guard.Fraction(value); }
        }

        /// <summary>
        /// Weight in the overall score.
        /// Minimum 0.
        /// </summary>
        public double? Weight
        {
            get { return _Weight; }
            set { _Weight = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Lower bound of the interval.
        /// Minimum 0, maximum 1.
        /// </summary>
        public double? Low
        {
            get { return _Low; }
            set { _Low = Guard.Fraction(value); }
        }

        /// <summary>
        /// Upper bound of the interval.
        /// Minimum 0, maximum 1.
        /// </summary>
        public double? High
        {
            get { return _High; }
            set { _High = Guard.Fraction(value); }
        }

        /// <summary>
        /// Half the width of the interval.
        /// Minimum 0.
        /// </summary>
        public double? HalfWidth
        {
            get { return _HalfWidth; }
            set { _HalfWidth = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// How the interval was calculated.
        /// </summary>
        public string? IntervalMethod { get; set; }

        /// <summary>
        /// Settings and numbers the score was calculated from.
        /// </summary>
        public Dictionary<string, string>? Inputs { get; set; }

        /// <summary>
        /// Cases counted.
        /// Minimum 0.
        /// </summary>
        public long? Cases
        {
            get { return _Cases; }
            set { _Cases = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Trials counted.
        /// Minimum 0.
        /// </summary>
        public long? Trials
        {
            get { return _Trials; }
            set { _Trials = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Trials that ended with an error.
        /// Minimum 0.
        /// </summary>
        public long? ErrorTrials
        {
            get { return _ErrorTrials; }
            set { _ErrorTrials = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Cases that were not applicable.
        /// Minimum 0.
        /// </summary>
        public long? NotApplicable
        {
            get { return _NotApplicable; }
            set { _NotApplicable = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Checks decided without a judge.
        /// Minimum 0.
        /// </summary>
        public long? DeterministicChecks
        {
            get { return _DeterministicChecks; }
            set { _DeterministicChecks = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Checks decided by a judge.
        /// Minimum 0.
        /// </summary>
        public long? JudgedChecks
        {
            get { return _JudgedChecks; }
            set { _JudgedChecks = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Score on trap cases.
        /// Minimum 0, maximum 1.
        /// </summary>
        public double? TrapScore
        {
            get { return _TrapScore; }
            set { _TrapScore = Guard.Fraction(value); }
        }

        /// <summary>
        /// Score on control cases.
        /// Minimum 0, maximum 1.
        /// </summary>
        public double? ControlScore
        {
            get { return _ControlScore; }
            set { _ControlScore = Guard.Fraction(value); }
        }

        /// <summary>
        /// Further numbers, by name.
        /// </summary>
        public Dictionary<string, double>? Metrics { get; set; }

        /// <summary>
        /// Confidence label.
        /// </summary>
        public ConfidenceLabelEnum? Confidence
        {
            get { return _Confidence; }
            set { _Confidence = value == null ? null : Guard.Defined(value.Value); }
        }

        /// <summary>
        /// Rules that kept the label from being higher.
        /// </summary>
        public List<string>? ConfidenceRules { get; set; }

        /// <summary>
        /// Cases left out of the score and why, by case id.
        /// </summary>
        public Dictionary<string, string>? ExcludedCases { get; set; }
    }
}
