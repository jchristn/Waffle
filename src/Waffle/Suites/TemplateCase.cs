namespace Waffle.Suites
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.Json;
    using System.Text.Json.Serialization;
    using Waffle.Cases;
    using Waffle.Serialization;

    /// <summary>
    /// An own case of a template: a case that is written out. It is complete in itself. Only the dimension and the sub-dimension
    /// come from the template, and the kind and the requirements when it has none of its own. Braces are literal text: there are no
    /// placeholders. It has exactly one of Prompt, Turns and Sessions.
    /// </summary>
    public class TemplateCase
    {
        /// <summary>
        /// Most characters of a name.
        /// </summary>
        public const int MaxNameLength = 200;

        private string _Id = "";
        private string? _Name = null;
        private string? _Replaces = null;
        private List<string>? _Requires = null;
        private List<TemplateTurn>? _Turns = null;
        private List<TemplateSession>? _Sessions = null;
        private List<GraderSpec> _Graders = new List<GraderSpec>();
        private List<ToolCallPlan>? _ReferenceToolCalls = null;
        private int? _ToolIterations = null;
        private Dictionary<string, string>? _Parameters = null;
        private List<string>? _GridParameters = null;
        private Dictionary<string, string>? _Hints = null;

        /// <summary>
        /// Id, unique in the template. See <see cref="CaseKeys.IsId"/>. Null becomes empty, which the loader refuses.
        /// </summary>
        public string Id
        {
            get { return _Id; }
            set { _Id = value ?? ""; }
        }

        /// <summary>
        /// Name for people, or null (default). At most <see cref="MaxNameLength"/> characters.
        /// </summary>
        /// <exception cref="ArgumentException">Too long.</exception>
        public string? Name
        {
            get { return _Name; }
            set { _Name = Guard.AtMost(value, MaxNameLength); }
        }

        /// <summary>
        /// False turns the case off. When it takes the place of a generated case, that one does not run either. Null (default) is on.
        /// </summary>
        public bool? Enabled { get; set; }

        /// <summary>
        /// Whether the case is on.
        /// </summary>
        [JsonIgnore]
        public bool IsEnabled
        {
            get { return Enabled != false; }
        }

        /// <summary>
        /// Key of the generated case whose place it takes, for example v3, or null (default) for a case beside the generated ones.
        /// The case keeps the id of the generated one. Blank becomes null.
        /// </summary>
        public string? Replaces
        {
            get { return _Replaces; }
            set { _Replaces = String.IsNullOrWhiteSpace(value) ? null : value; }
        }

        /// <summary>
        /// trap, control or standard. Null (default) takes the kind of the template.
        /// </summary>
        public string? Kind { get; set; }

        /// <summary>
        /// Capabilities needed, as in a template. Null (default) takes those of the template. No entry may be null.
        /// </summary>
        /// <exception cref="ArgumentException">An entry is null.</exception>
        public List<string>? Requires
        {
            get { return _Requires; }
            set { _Requires = value == null ? null : Guard.NoNulls(value); }
        }

        /// <summary>
        /// System prompt, or null (default). Not with Sessions.
        /// </summary>
        public string? System { get; set; }

        /// <summary>
        /// The user message of a case with one turn.
        /// </summary>
        public string? Prompt { get; set; }

        /// <summary>
        /// User turns of one conversation. No entry may be null.
        /// </summary>
        /// <exception cref="ArgumentException">An entry is null.</exception>
        public List<TemplateTurn>? Turns
        {
            get { return _Turns; }
            set { _Turns = value == null ? null : Guard.NoNulls(value); }
        }

        /// <summary>
        /// Several separate conversations. At most <see cref="CaseTemplate.MaxSessions"/>, without null.
        /// </summary>
        /// <exception cref="ArgumentException">Too many, or one is null.</exception>
        public List<TemplateSession>? Sessions
        {
            get { return _Sessions; }
            set { _Sessions = Guard.Items(value, CaseTemplate.MaxSessions); }
        }

        /// <summary>
        /// Tool environment, or null (default). Not with Sessions, which have their own.
        /// </summary>
        public TemplateTools? Tools { get; set; }

        /// <summary>
        /// Graders and their checks. At least one. Null becomes empty; an entry must not be null.
        /// </summary>
        /// <exception cref="ArgumentException">An entry is null.</exception>
        public List<GraderSpec> Graders
        {
            get { return _Graders; }
            set { _Graders = value == null ? new List<GraderSpec>() : Guard.NoNulls(value); }
        }

        /// <summary>
        /// Reference response. Only with Prompt; a turn has its own.
        /// </summary>
        public string? Reference { get; set; }

        /// <summary>
        /// Tool calls that the reference makes before its final text. Only with Prompt; a turn has its own.
        /// At most <see cref="TemplateTurn.MaxToolCalls"/>, without null.
        /// </summary>
        /// <exception cref="ArgumentException">Too many, or one is null.</exception>
        public List<ToolCallPlan>? ReferenceToolCalls
        {
            get { return _ReferenceToolCalls; }
            set { _ReferenceToolCalls = Guard.Items(value, TemplateTurn.MaxToolCalls); }
        }

        /// <summary>
        /// Rounds of tool calls that a turn needs. A trial uses the larger of this and the limit of the run. Null (default) uses the
        /// limit of the run. Minimum 1, maximum <see cref="CaseTemplate.MaxToolIterations"/>.
        /// </summary>
        /// <exception cref="Waffle.Exceptions.WaffleConfigurationException">Out of range.</exception>
        public int? ToolIterations
        {
            get { return _ToolIterations; }
            set { _ToolIterations = Guard.Setting(value, 1, CaseTemplate.MaxToolIterations); }
        }

        /// <summary>
        /// True when the wording of the answer line is a part of what the case tests. Default false.
        /// See <see cref="CaseInstance.TestsAnswerLine"/>.
        /// </summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public bool TestsAnswerLine { get; set; } = false;

        /// <summary>
        /// Values that the report shows with the case, or null (default). No value may be null. They replace nothing in the texts.
        /// </summary>
        /// <exception cref="ArgumentException">A value is null.</exception>
        public Dictionary<string, string>? Parameters
        {
            get { return _Parameters; }
            set { _Parameters = Guard.Map(value); }
        }

        /// <summary>
        /// Name of the entry of Parameters that the sub-dimension reports as a curve, or null (default).
        /// </summary>
        public string? CurveParameter { get; set; }

        /// <summary>
        /// Names of the two entries of Parameters (row, column) that the sub-dimension reports as a grid, or null (default).
        /// </summary>
        /// <exception cref="ArgumentException">An entry is null.</exception>
        public List<string>? GridParameters
        {
            get { return _GridParameters; }
            set { _GridParameters = value == null ? null : Guard.NoNulls(value); }
        }

        /// <summary>
        /// Data for stub models, or null (default). Never sent to the subject. No value may be null.
        /// </summary>
        /// <exception cref="ArgumentException">A value is null.</exception>
        public Dictionary<string, string>? Hints
        {
            get { return _Hints; }
            set { _Hints = Guard.Map(value); }
        }

        /// <summary>
        /// Write a case down as an own case with the same content.
        /// </summary>
        /// <param name="source">Case. Not null, with a turn in each session.</param>
        /// <param name="id">Id of the own case. See <see cref="CaseKeys.IsId"/>.</param>
        /// <param name="replaces">Key of the generated case whose place it takes, or null.</param>
        /// <returns>Own case. It shares no list or map with the source.</returns>
        /// <exception cref="ArgumentNullException">Source or id is null.</exception>
        /// <exception cref="ArgumentException">The id or the key is not valid, or the case has no conversation.</exception>
        public static TemplateCase From(CaseInstance source, string id, string? replaces)
        {
            ArgumentNullException.ThrowIfNull(source);
            ArgumentNullException.ThrowIfNull(id);
            if (!CaseKeys.IsId(id)) throw new ArgumentException("'" + id + "' cannot be the id of an own case.", nameof(id));
            if (replaces != null && CaseKeys.Variant(replaces) == null) throw new ArgumentException("'" + replaces + "' is not the key of a generated case.", nameof(replaces));
            if (source.Sessions.Count < 1 || source.Sessions.Any(s => s.Turns.Count < 1)) throw new ArgumentException("The case has no conversation, or one without a turn.", nameof(source));
            TemplateCase ret = new TemplateCase
            {
                Id = id,
                Name = source.Name,
                Replaces = replaces,
                Kind = Camel(source.Kind.ToString()),
                Requires = source.Requires.Select(r => Camel(r.ToString())).ToList(),
                Graders = JsonSerializer.Deserialize(JsonSerializer.Serialize(source.Graders, WaffleJsonContext.Default.ListGraderSpec), WaffleJsonContext.Default.ListGraderSpec) ?? new List<GraderSpec>(),
                // Zero is no request, and a trial never uses more than the maximum.
                ToolIterations = source.ToolIterations == null || source.ToolIterations < 1 ? null : Math.Min(source.ToolIterations.Value, CaseTemplate.MaxToolIterations),
                TestsAnswerLine = source.TestsAnswerLine,
                Parameters = Copy(source.Parameters),
                CurveParameter = source.CurveParameter,
                GridParameters = source.GridParameters == null ? null : new List<string>(source.GridParameters),
                Hints = Copy(source.Hints)
            };
            SessionScript first = source.Sessions[0];
            if (source.Sessions.Count > 1)
            {
                ret.Sessions = source.Sessions.Select(s => new TemplateSession { System = s.System, Turns = TurnsOf(s), Tools = ToolsOf(s.Tools), CarriedFiles = s.CarriedFiles == null ? null : new List<string>(s.CarriedFiles) }).ToList();
                return ret;
            }
            ret.System = first.System;
            ret.Tools = ToolsOf(first.Tools);
            TurnScript only = first.Turns[0];
            // A single prompt has no place for a tag or hints of its turn, and must not be blank.
            if (first.Turns.Count > 1 || only.Tag != null || only.Hints.Count > 0 || only.Branches != null || String.IsNullOrWhiteSpace(only.User))
            {
                ret.Turns = TurnsOf(first);
                return ret;
            }
            ret.Prompt = only.User;
            ret.Reference = only.Reference.Text;
            ret.ReferenceToolCalls = CallsOf(only.Reference);
            return ret;
        }

        /// <summary>
        /// The case as a literal template without parameters, so that both are checked and built in one way.
        /// </summary>
        /// <param name="template">Template that holds the case.</param>
        internal CaseTemplate AsTemplate(CaseTemplate template)
        {
            Guard.NotNull(template, nameof(template));
            return new CaseTemplate
            {
                Id = template.Id, SubDimension = template.SubDimension, Kind = Kind ?? template.Kind, Requires = Requires ?? template.Requires,
                System = System, Prompt = Prompt, Turns = Turns, Sessions = Sessions, Tools = Tools, Graders = Graders,
                Reference = Reference, ReferenceToolCalls = ReferenceToolCalls, ToolIterations = ToolIterations, Hints = Hints
            };
        }

        private static List<TemplateTurn> TurnsOf(SessionScript session)
        {
            return session.Turns.Select(t => new TemplateTurn { User = t.User, Tag = t.Tag, Given = t.Given, Reference = t.Given == null ? t.Reference.Text : null, ReferenceToolCalls = CallsOf(t.Reference), Hints = Copy(t.Hints), Branches = t.Branches == null || t.Branches.Count < 1 ? null : t.Branches.Select(BranchOf).ToList() }).ToList();
        }

        private static TemplateBranch BranchOf(TurnBranch source)
        {
            // A copy through JSON, as for the tools.
            TurnBranch b = JsonSerializer.Deserialize(JsonSerializer.Serialize(source, WaffleJsonContext.Default.TurnBranch), WaffleJsonContext.Default.TurnBranch) ?? new TurnBranch();
            return new TemplateBranch
            {
                Id = b.Id, Called = b.Called.Count < 1 ? null : b.Called, Rules = b.Rules.Count < 1 ? null : b.Rules, Said = b.Said.Count < 1 ? null : b.Said,
                User = b.Turn.User, Tag = b.Turn.Tag, Reference = b.Turn.Reference.Text, ReferenceToolCalls = CallsOf(b.Turn.Reference), Hints = Copy(b.Turn.Hints)
            };
        }

        private static List<ToolCallPlan>? CallsOf(ReferenceResponse reference)
        {
            return reference.ToolCalls.Count < 1 ? null : reference.ToolCalls.Select(c => new ToolCallPlan { Name = c.Name, ArgumentsJson = c.ArgumentsJson, Step = c.Step }).ToList();
        }

        private static TemplateTools? ToolsOf(ToolEnvironment? source)
        {
            if (source == null) return null;
            // A copy, so that a later edit of the case does not reach the source.
            ToolEnvironment env = JsonSerializer.Deserialize(JsonSerializer.Serialize(source, WaffleJsonContext.Default.ToolEnvironment), WaffleJsonContext.Default.ToolEnvironment) ?? new ToolEnvironment();
            return new TemplateTools
            {
                Tools = env.Tools.Count < 1 ? null : env.Tools,
                CustomTools = env.CustomTools.Count < 1 ? null : env.CustomTools,
                Files = Copy(env.Files),
                Scripted = env.Scripted.Count < 1 ? null : env.Scripted,
                Actions = env.Actions.Count < 1 ? null : env.Actions,
                FailWrites = env.FailWrites.Count < 1 ? null : env.FailWrites
            };
        }

        private static Dictionary<string, string>? Copy(Dictionary<string, string> source)
        {
            return source.Count < 1 ? null : new Dictionary<string, string>(source);
        }

        private static string Camel(string name)
        {
            return Char.ToLowerInvariant(name[0]) + name.Substring(1);
        }
    }
}
