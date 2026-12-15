namespace Waffle.Cases
{
    using System.Collections.Generic;

    /// <summary>
    /// One instance of a case template with its parameters drawn from the seed: the sessions to run, the checks to grade and a reference response.
    /// </summary>
    public class CaseInstance
    {
        /// <summary>
        /// Case id, for example instructions.capacity/20/v2. Unique within a run.
        /// </summary>
        public string CaseId { get; set; } = "";

        /// <summary>
        /// Template id, for example instructions.capacity.
        /// </summary>
        public string TemplateId { get; set; } = "";

        /// <summary>
        /// Dimension id.
        /// </summary>
        public string Dimension { get; set; } = "";

        /// <summary>
        /// Sub-dimension id.
        /// </summary>
        public string SubDimension { get; set; } = "";

        /// <summary>
        /// Trap, control or standard.
        /// </summary>
        public CaseKindEnum Kind { get; set; } = CaseKindEnum.Standard;

        /// <summary>
        /// Capabilities the case needs.
        /// </summary>
        public List<RequirementEnum> Requires { get; set; } = new List<RequirementEnum>();

        /// <summary>
        /// Zero-based variant index.
        /// </summary>
        public int Variant { get; set; } = 0;

        /// <summary>
        /// Index of the prompt wording used (0 is the main prompt).
        /// </summary>
        public int ParaphraseIndex { get; set; } = 0;

        /// <summary>
        /// Parameters drawn for this case, recorded in the report.
        /// </summary>
        public Dictionary<string, string> Parameters { get; set; } = new Dictionary<string, string>();

        /// <summary>
        /// Sessions to run. At least one.
        /// </summary>
        public List<SessionScript> Sessions { get; set; } = new List<SessionScript>();

        /// <summary>
        /// Graders and their checks.
        /// </summary>
        public List<GraderSpec> Graders { get; set; } = new List<GraderSpec>();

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
        public int? ToolIterations { get; set; }

        /// <summary>
        /// Reference data for stub models and self-tests. Never sent to the subject.
        /// </summary>
        public Dictionary<string, string> Hints { get; set; } = new Dictionary<string, string>();
    }
}
