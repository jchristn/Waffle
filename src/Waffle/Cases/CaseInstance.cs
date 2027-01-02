namespace Waffle.Cases
{
    using System;
    using System.Collections.Generic;
    using System.Text.Json.Serialization;

    /// <summary>
    /// One instance of a case template with its parameters drawn from the seed: the sessions to run, the checks to grade and a reference response.
    /// </summary>
    public class CaseInstance
    {
        private string? _Name = null;
        private string _CaseId = "";
        private string _TemplateId = "";
        private string _Dimension = "";
        private string _SubDimension = "";
        private List<RequirementEnum> _Requires = new List<RequirementEnum>();
        private int _Variant = 0;
        private int _ParaphraseIndex = 0;
        private Dictionary<string, string> _Parameters = new Dictionary<string, string>();
        private List<SessionScript> _Sessions = new List<SessionScript>();
        private List<GraderSpec> _Graders = new List<GraderSpec>();
        private int? _ToolIterations = null;
        private Dictionary<string, string> _Hints = new Dictionary<string, string>();
        private CaseKindEnum _Kind = CaseKindEnum.Standard;
        private CaseOriginEnum _Origin = CaseOriginEnum.Generated;

        /// <summary>
        /// Case id, for example instructions.capacity/20/v2. Unique within a run.
        /// </summary>
        public string CaseId
        {
            get { return _CaseId; }
            set { _CaseId = value ?? ""; }
        }

        /// <summary>
        /// Template id, for example instructions.capacity.
        /// </summary>
        public string TemplateId
        {
            get { return _TemplateId; }
            set { _TemplateId = value ?? ""; }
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
        /// Trap, control or standard.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">Not a known value.</exception>
        public CaseKindEnum Kind
        {
            get { return _Kind; }
            set { _Kind = Guard.Defined(value); }
        }

        /// <summary>
        /// Capabilities the case needs.
        /// </summary>
        public List<RequirementEnum> Requires
        {
            get { return _Requires; }
            set { _Requires = value ?? new List<RequirementEnum>(); }
        }

        /// <summary>
        /// Zero-based variant index. Of an own case that takes no place of a generated one, its position in the list of own cases.
        /// </summary>
        public int Variant
        {
            get { return _Variant; }
            set { _Variant = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Index of the prompt wording used (0 is the main prompt).
        /// </summary>
        public int ParaphraseIndex
        {
            get { return _ParaphraseIndex; }
            set { _ParaphraseIndex = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Parameters drawn for this case, recorded in the report.
        /// </summary>
        public Dictionary<string, string> Parameters
        {
            get { return _Parameters; }
            set { _Parameters = value ?? new Dictionary<string, string>(); }
        }

        /// <summary>
        /// Sessions to run. At least one.
        /// </summary>
        public List<SessionScript> Sessions
        {
            get { return _Sessions; }
            set { _Sessions = value ?? new List<SessionScript>(); }
        }

        /// <summary>
        /// Graders and their checks.
        /// </summary>
        public List<GraderSpec> Graders
        {
            get { return _Graders; }
            set { _Graders = value ?? new List<GraderSpec>(); }
        }

        /// <summary>
        /// When set, the name of the numeric parameter the sub-dimension reports as a curve (for example rules).
        /// </summary>
        public string? CurveParameter { get; set; }

        /// <summary>
        /// When set, the two parameters (row, column) the sub-dimension reports as a grid (for example length and depth).
        /// </summary>
        public List<string>? GridParameters { get; set; }

        /// <summary>
        /// When set, the tool-iteration limit this case needs: a trial uses the larger of this and the run's
        /// MaxToolIterations, capped at 100. Generators set it for long multi-step tasks so a model that makes one
        /// tool call per step can still finish. Null uses the run's limit.
        /// </summary>
        public int? ToolIterations
        {
            get { return _ToolIterations; }
            set { _ToolIterations = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// True for a case that a generator adds only because the context limit of the run allows it. It runs and is scored, but it does
        /// not count toward the case targets, so a higher limit never takes the place of another case. Default false.
        /// </summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public bool IsExtra { get; set; } = false;

        /// <summary>
        /// True when the wording of the answer line is a part of what the case tests, for example a reply rule far from the
        /// question. The answer then counts only on that line. In the dimensions output and instructions it always does.
        /// </summary>
        public bool TestsAnswerLine { get; set; } = false;

        /// <summary>
        /// Reference data for stub models and self-tests. Never sent to the subject.
        /// </summary>
        public Dictionary<string, string> Hints
        {
            get { return _Hints; }
            set { _Hints = value ?? new Dictionary<string, string>(); }
        }

        /// <summary>
        /// Whether a generator or the parameters of a template made the case, or it is written out in the suite. Default Generated.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">Not a known value.</exception>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public CaseOriginEnum Origin
        {
            get { return _Origin; }
            set { _Origin = Guard.Defined(value); }
        }

        /// <summary>
        /// Name of an own case, for people. Null when it has none; blank becomes null.
        /// </summary>
        public string? Name
        {
            get { return _Name; }
            set { _Name = String.IsNullOrWhiteSpace(value) ? null : value; }
        }
    }
}
