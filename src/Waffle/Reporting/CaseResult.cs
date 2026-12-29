namespace Waffle.Reporting
{
    using System;
    using System.Collections.Generic;
    using System.Text.Json.Serialization;
    using Waffle.Suites;

    /// <summary>
    /// All trials of one case.
    /// </summary>
    public class CaseResult
    {
        private string _CaseId = "";
        private string? _Name = null;
        private string _Template = "";
        private string _Dimension = "";
        private string _SubDimension = "";
        private string _Kind = "standard";
        private int _Variant = 0;
        private int _ParaphraseIndex = 0;
        private Dictionary<string, string> _Parameters = new Dictionary<string, string>();
        private string _Status = "graded";
        private double? _Score = null;
        private List<TrialResult> _Trials = new List<TrialResult>();

        /// <summary>
        /// Case id.
        /// </summary>
        public string CaseId
        {
            get { return _CaseId; }
            set { _CaseId = value ?? ""; }
        }

        /// <summary>
        /// Name that a person gave an own case, or null (default) when it has none. Blank becomes null, and a longer one is cut after
        /// <see cref="TemplateCase.MaxNameLength"/> characters.
        /// </summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Name
        {
            get { return _Name; }
            set
            {
                _Name = String.IsNullOrWhiteSpace(value) ? null : value;
                if (_Name == null || _Name.Length <= TemplateCase.MaxNameLength) return;
                // Not between the two halves of a character.
                _Name = _Name.Substring(0, TemplateCase.MaxNameLength - (Char.IsHighSurrogate(_Name[TemplateCase.MaxNameLength - 1]) ? 1 : 0));
            }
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
        /// trap, control or standard.
        /// </summary>
        public string Kind
        {
            get { return _Kind; }
            set { _Kind = value ?? "standard"; }
        }

        /// <summary>
        /// Variant index.
        /// </summary>
        public int Variant
        {
            get { return _Variant; }
            set { _Variant = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Paraphrase index.
        /// </summary>
        public int ParaphraseIndex
        {
            get { return _ParaphraseIndex; }
            set { _ParaphraseIndex = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Parameters.
        /// </summary>
        public Dictionary<string, string> Parameters
        {
            get { return _Parameters; }
            set { _Parameters = value ?? new Dictionary<string, string>(); }
        }

        /// <summary>
        /// graded, notApplicable or notRun.
        /// </summary>
        public string Status
        {
            get { return _Status; }
            set { _Status = value ?? "graded"; }
        }

        /// <summary>
        /// Why the case is not applicable or not run.
        /// </summary>
        public string? Reason { get; set; }

        /// <summary>
        /// Mean trial score, or null when not graded.
        /// </summary>
        public double? Score
        {
            get { return _Score; }
            set { _Score = Guard.Fraction(value); }
        }

        /// <summary>
        /// Every trial fully passed (pass^k).
        /// </summary>
        public bool PassAll { get; set; } = false;

        /// <summary>
        /// At least one trial fully passed (pass@k).
        /// </summary>
        public bool PassAny { get; set; } = false;

        /// <summary>
        /// Whether the case is not applicable because its prompt did not fit the context window of the endpoint, or was cut there.
        /// </summary>
        public bool PromptTooLong { get; set; } = false;

        /// <summary>
        /// Trials.
        /// </summary>
        public List<TrialResult> Trials
        {
            get { return _Trials; }
            set { _Trials = value ?? new List<TrialResult>(); }
        }
    }
}
