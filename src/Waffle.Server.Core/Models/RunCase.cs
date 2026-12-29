namespace Waffle.Server.Core.Models
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// One generated case and its result.
    /// </summary>
    public class RunCase : IEntity
    {
        private string _Id = Ids.New(Ids.RunCase);
        private string _TenantId = "";
        private string _RunId = "";
        private int _Position = 0;
        private string _CaseKey = "";
        private string? _CaseName = null;
        private string _Template = "";
        private string _Dimension = "";
        private string _SubDimension = "";
        private string _Kind = "";
        private int _Variant = 0;
        private int _ParaphraseIndex = 0;
        private Dictionary<string, string> _Parameters = new Dictionary<string, string>();
        private string _Status = "";
        private double? _Score = null;
        private int _TrialCount = 0;
        private int _CompletedTrials = 0;
        private int _ErrorCount = 0;
        private int _TruncatedTrials = 0;
        private long _DurationMs = 0;
        private long _InputTokens = 0;
        private long _OutputTokens = 0;
        private DateTime _CreatedUtc = Require.Now();

        /// <summary>
        /// Record id with the prefix <c>cas_</c>.
        /// </summary>
        public string Id
        {
            get { return _Id; }
            set { _Id = Require.NotBlank(value); }
        }

        /// <summary>
        /// Tenant.
        /// </summary>
        public string TenantId
        {
            get { return _TenantId; }
            set { _TenantId = Require.NotBlank(value); }
        }

        /// <summary>
        /// Run.
        /// </summary>
        public string RunId
        {
            get { return _RunId; }
            set { _RunId = Require.NotBlank(value); }
        }

        /// <summary>
        /// Order in the report.
        /// </summary>
        public int Position
        {
            get { return _Position; }
            set { _Position = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Case id inside the run, stable across runs with the same seed.
        /// </summary>
        public string CaseKey
        {
            get { return _CaseKey; }
            set { _CaseKey = Require.NotBlank(value); }
        }

        /// <summary>
        /// Name that a person gave a case of their own, or null. At most 200 characters.
        /// </summary>
        public string? CaseName
        {
            get { return _CaseName; }
            set { _CaseName = Require.MaxLength(value, Waffle.Suites.TemplateCase.MaxNameLength); }
        }

        /// <summary>
        /// Template id.
        /// </summary>
        public string Template
        {
            get { return _Template; }
            set { _Template = value ?? ""; }
        }

        /// <summary>
        /// Dimension id.
        /// </summary>
        public string Dimension
        {
            get { return _Dimension; }
            set { _Dimension = value ?? ""; }
        }

        /// <summary>
        /// Sub-dimension id.
        /// </summary>
        public string SubDimension
        {
            get { return _SubDimension; }
            set { _SubDimension = value ?? ""; }
        }

        /// <summary>
        /// <c>trap</c>, <c>control</c> or <c>standard</c>.
        /// </summary>
        public string Kind
        {
            get { return _Kind; }
            set { _Kind = value ?? ""; }
        }

        /// <summary>
        /// Variant number.
        /// </summary>
        public int Variant
        {
            get { return _Variant; }
            set { _Variant = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Paraphrase used.
        /// </summary>
        public int ParaphraseIndex
        {
            get { return _ParaphraseIndex; }
            set { _ParaphraseIndex = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Generated parameters.
        /// </summary>
        public Dictionary<string, string> Parameters
        {
            get { return _Parameters; }
            set { _Parameters = Require.NoNulls(value); }
        }

        /// <summary>
        /// <c>graded</c>, <c>error</c> when every trial ended in an error, <c>notApplicable</c>, <c>notRun</c>, or <c>running</c> when a trial has started and not all have ended.
        /// </summary>
        public string Status
        {
            get { return _Status; }
            set { _Status = value ?? ""; }
        }

        /// <summary>
        /// Why it was not graded.
        /// </summary>
        public string? Reason { get; set; }

        /// <summary>
        /// Score, 0 to 1.
        /// </summary>
        public double? Score
        {
            get { return _Score; }
            set { _Score = Require.Fraction(value); }
        }

        /// <summary>
        /// Whether every trial passed.
        /// </summary>
        public bool PassAll { get; set; } = false;

        /// <summary>
        /// Whether any trial passed.
        /// </summary>
        public bool PassAny { get; set; } = false;

        /// <summary>
        /// Trials.
        /// </summary>
        public int TrialCount
        {
            get { return _TrialCount; }
            set { _TrialCount = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Trials that have ended.
        /// </summary>
        public int CompletedTrials
        {
            get { return _CompletedTrials; }
            set { _CompletedTrials = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Trials that ended in an error.
        /// </summary>
        public int ErrorCount
        {
            get { return _ErrorCount; }
            set { _ErrorCount = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Trials with a reply that was cut off at a token limit.
        /// </summary>
        public int TruncatedTrials
        {
            get { return _TruncatedTrials; }
            set { _TruncatedTrials = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Whether it is not applicable because its prompt did not fit the context window of the endpoint, or was cut there.
        /// </summary>
        public bool PromptTooLong { get; set; } = false;

        /// <summary>
        /// Total time of its trials.
        /// </summary>
        public long DurationMs
        {
            get { return _DurationMs; }
            set { _DurationMs = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Input tokens.
        /// </summary>
        public long InputTokens
        {
            get { return _InputTokens; }
            set { _InputTokens = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Output tokens.
        /// </summary>
        public long OutputTokens
        {
            get { return _OutputTokens; }
            set { _OutputTokens = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// When the record was created.
        /// </summary>
        public DateTime CreatedUtc
        {
            get { return _CreatedUtc; }
            set { _CreatedUtc = Require.Utc(value); }
        }
    }
}
