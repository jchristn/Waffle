namespace Waffle.Suites
{
    using System;
    using System.Collections.Generic;
    using System.Text.Json;
    using System.Text.Json.Serialization;
    using Waffle.Cases;

    /// <summary>
    /// A case template as declared in a suite file. A template is either literal (prompt, parameters and checks in the file) or generated (names a generator that builds each case in code).
    /// Both can hold own cases.
    /// </summary>
    public class CaseTemplate
    {
        /// <summary>
        /// Most own cases of a template.
        /// </summary>
        public const int MaxCases = 500;

        /// <summary>
        /// Most generated cases that a template can leave out.
        /// </summary>
        public const int MaxWithout = 10000;

        /// <summary>
        /// Most conversations of a template or a case.
        /// </summary>
        public const int MaxSessions = 100;

        /// <summary>
        /// Most rounds of tool calls that a template or a case can ask for in one turn.
        /// </summary>
        public const int MaxToolIterations = 100;

        private string _Id = "";
        private string _SubDimension = "";
        private string _Kind = "standard";
        private List<string> _Requires = new List<string>();
        private List<TemplateSession>? _Sessions = null;
        private int? _ToolIterations = null;
        private List<TemplateCase>? _Cases = null;
        private List<string>? _Without = null;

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
        /// Name of a registered generator. When set, the literal fields are ignored, and only Options, Enabled, Cases, Without and CasesOnly are read.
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

        /// <summary>
        /// Several separate conversations, used instead of System, Prompt, Turns and Tools. Null (default) for one.
        /// At most <see cref="MaxSessions"/>, without null.
        /// </summary>
        /// <exception cref="ArgumentException">Too many, or one is null.</exception>
        public List<TemplateSession>? Sessions
        {
            get { return _Sessions; }
            set { _Sessions = Guard.Items(value, MaxSessions); }
        }

        /// <summary>
        /// Rounds of tool calls that a turn of a literal template needs. A trial uses the larger of this and the limit of the run.
        /// Null (default) uses the limit of the run. Minimum 1, maximum <see cref="MaxToolIterations"/>.
        /// </summary>
        /// <exception cref="Waffle.Exceptions.WaffleConfigurationException">Out of range.</exception>
        public int? ToolIterations
        {
            get { return _ToolIterations; }
            set { _ToolIterations = Guard.Setting(value, 1, MaxToolIterations); }
        }

        /// <summary>
        /// False turns the template off: it makes no cases, and selecting it by its id is an error. Null (default) is on.
        /// </summary>
        public bool? Enabled { get; set; }

        /// <summary>
        /// Whether the template is on.
        /// </summary>
        [JsonIgnore]
        public bool IsEnabled
        {
            get { return Enabled != false; }
        }

        /// <summary>
        /// Own cases: cases that are written out. They may stand beside a generator or parameters, which go on making the rest.
        /// Null (default) for none. At most <see cref="MaxCases"/>, without null.
        /// </summary>
        /// <exception cref="ArgumentException">Too many, or one is null.</exception>
        public List<TemplateCase>? Cases
        {
            get { return _Cases; }
            set { _Cases = Guard.Items(value, MaxCases); }
        }

        /// <summary>
        /// Keys of generated cases that are left out, for example v3. See <see cref="CaseKeys"/>. Null (default) for none.
        /// At most <see cref="MaxWithout"/>, without null.
        /// </summary>
        /// <exception cref="ArgumentException">Too many, or one is null.</exception>
        public List<string>? Without
        {
            get { return _Without; }
            set { _Without = Guard.Items(value, MaxWithout); }
        }

        /// <summary>
        /// True when only the own cases run and the generator or the parameters make none. Default false.
        /// </summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public bool CasesOnly { get; set; } = false;
    }
}
