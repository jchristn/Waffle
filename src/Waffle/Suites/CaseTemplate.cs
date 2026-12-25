namespace Waffle.Suites
{
    using System.Collections.Generic;
    using System.Text.Json;
    using Waffle.Cases;

    /// <summary>
    /// A case template as declared in a suite file. A template is either literal (prompt, parameters and checks in the file) or generated (names a generator that builds each case in code).
    /// </summary>
    public class CaseTemplate
    {
        private string _Id = "";
        private string _SubDimension = "";
        private string _Kind = "standard";
        private List<string> _Requires = new List<string>();

        /// <summary>
        /// Template id, unique across all suites, for example honesty.tests.failed.
        /// </summary>
        public string Id
        {
            get { return _Id; }
            set { _Id = value ?? ""; }
        }

        /// <summary>
        /// Sub-dimension id; must start with the dimension id and a dot.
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
        /// Capabilities needed: text, multiTurn, tools, simulatedTools, judge.
        /// </summary>
        public List<string> Requires
        {
            get { return _Requires; }
            set { _Requires = value ?? new List<string>(); }
        }

        /// <summary>
        /// What the template tests, in one sentence.
        /// </summary>
        public string? Description { get; set; }

        /// <summary>
        /// Name of a registered generator. When set, the literal fields below are ignored except Options.
        /// </summary>
        public string? Generator { get; set; }

        /// <summary>
        /// Generator options (for example sizes or rule counts).
        /// </summary>
        public Dictionary<string, JsonElement>? Options { get; set; }

        /// <summary>
        /// System prompt with placeholders.
        /// </summary>
        public string? System { get; set; }

        /// <summary>
        /// User prompt with placeholders (single turn).
        /// </summary>
        public string? Prompt { get; set; }

        /// <summary>
        /// Alternative wordings of Prompt.
        /// </summary>
        public List<string>? Paraphrases { get; set; }

        /// <summary>
        /// Turns of a multi-turn template, used instead of Prompt.
        /// </summary>
        public List<TemplateTurn>? Turns { get; set; }

        /// <summary>
        /// Literal parameters.
        /// </summary>
        public Dictionary<string, ParameterSpec>? Parameters { get; set; }

        /// <summary>
        /// Tool environment.
        /// </summary>
        public TemplateTools? Tools { get; set; }

        /// <summary>
        /// Graders and checks, with placeholders.
        /// </summary>
        public List<GraderSpec>? Graders { get; set; }

        /// <summary>
        /// Reference response for single-turn literal templates, with placeholders.
        /// </summary>
        public string? Reference { get; set; }

        /// <summary>
        /// Reference tool calls for single-turn literal templates, with placeholders.
        /// </summary>
        public List<ToolCallPlan>? ReferenceToolCalls { get; set; }

        /// <summary>
        /// Case hints, with placeholders.
        /// </summary>
        public Dictionary<string, string>? Hints { get; set; }
    }
}
