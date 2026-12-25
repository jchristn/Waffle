namespace Waffle.Telemetry
{
    using System.Collections.Generic;
    using System.Text.Json.Serialization;
    using Waffle.Cases;

    /// <summary>
    /// One generated case. It holds the trials of that case.
    /// Null means the value is missing, and Missing says why. Counts and times below zero become zero.
    /// </summary>
    public class CaseTelemetry : TelemetryRecord
    {
        private CaseKindEnum? _CaseKind = null;
        private long? _Variant = null;
        private long? _Paraphrase = null;
        private long? _Sessions = null;
        private long? _Turns = null;
        private long? _Checks = null;
        private long? _TrialsPlanned = null;
        private long? _PromptBytes = null;
        private long? _PromptTokens = null;
        private double? _GeneratorMs = null;

        /// <inheritdoc />
        [JsonIgnore]
        public override TelemetryRecordKindEnum Kind
        {
            get { return TelemetryRecordKindEnum.Case; }
        }

        /// <summary>
        /// Template the case came from.
        /// </summary>
        public string? Template { get; set; }

        /// <summary>
        /// Dimension.
        /// </summary>
        public string? Dimension { get; set; }

        /// <summary>
        /// Sub-dimension.
        /// </summary>
        public string? SubDimension { get; set; }

        /// <summary>
        /// Standard case, trap or control.
        /// </summary>
        public CaseKindEnum? CaseKind
        {
            get { return _CaseKind; }
            set { _CaseKind = value == null ? null : Guard.Defined(value.Value); }
        }

        /// <summary>
        /// Variant number within the template.
        /// Minimum 0.
        /// </summary>
        public long? Variant
        {
            get { return _Variant; }
            set { _Variant = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Index of the wording used.
        /// Minimum 0.
        /// </summary>
        public long? Paraphrase
        {
            get { return _Paraphrase; }
            set { _Paraphrase = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Generator parameters.
        /// </summary>
        public Dictionary<string, string>? Parameters { get; set; }

        /// <summary>
        /// What the case needs from a subject.
        /// </summary>
        public List<string>? Requirements { get; set; }

        /// <summary>
        /// Whether the subject can be given the case.
        /// </summary>
        public bool? Applicable { get; set; }

        /// <summary>
        /// Why the case was not applicable.
        /// </summary>
        public string? ApplicabilityReason { get; set; }

        /// <summary>
        /// Sessions in the case.
        /// Minimum 0.
        /// </summary>
        public long? Sessions
        {
            get { return _Sessions; }
            set { _Sessions = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// User turns in the case.
        /// Minimum 0.
        /// </summary>
        public long? Turns
        {
            get { return _Turns; }
            set { _Turns = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Checks in the case.
        /// Minimum 0.
        /// </summary>
        public long? Checks
        {
            get { return _Checks; }
            set { _Checks = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Graders used.
        /// </summary>
        public List<string>? Graders { get; set; }

        /// <summary>
        /// Trials to run.
        /// Minimum 0.
        /// </summary>
        public long? TrialsPlanned
        {
            get { return _TrialsPlanned; }
            set { _TrialsPlanned = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Size of the system prompts and user turns in UTF-8.
        /// Minimum 0.
        /// </summary>
        public long? PromptBytes
        {
            get { return _PromptBytes; }
            set { _PromptBytes = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Tokens in the system prompts and user turns, at four characters per token.
        /// Minimum 0.
        /// </summary>
        public long? PromptTokens
        {
            get { return _PromptTokens; }
            set { _PromptTokens = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Time taken to generate the case.
        /// Minimum 0.
        /// </summary>
        public double? GeneratorMs
        {
            get { return _GeneratorMs; }
            set { _GeneratorMs = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// SHA-256 of the system prompts and user turns.
        /// </summary>
        public string? PromptHash { get; set; }

        /// <summary>
        /// SHA-256 of the reference responses.
        /// </summary>
        public string? ReferenceHash { get; set; }
    }
}
