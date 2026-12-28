namespace Waffle.Server.Core.Authoring
{
    using System.Collections.Generic;

    /// <summary>
    /// How the work of a task is checked. Which fields count depends on <c>type</c>, as in <c>docs/PACKS.md</c>. The others are null.
    /// </summary>
    public class PackTaskCheck
    {
        private string? _Type = null;
        private string? _Overlay = null;
        private List<PackCommandLine>? _Commands = null;
        private List<PackMistake>? _Mutants = null;
        private List<PackFilePair>? _Files = null;
        private List<PackFinding>? _Seeded = null;
        private int? _MinMatched = null;
        private int? _MaxFalsePositives = null;
        private List<string>? _FindingSections = null;
        private List<string>? _ExpectedVerdicts = null;
        private string? _VerdictTag = null;
        private string? _VerdictReader = null;
        private string? _Rubric = null;
        private string? _OutputSchemaJson = null;
        private string? _OutputSchemaName = null;

        /// <summary>
        /// A code of <c>packCheckType</c>.
        /// </summary>
        public string? Type
        {
            get { return _Type; }
            set { _Type = TestLimits.Name(value); }
        }

        /// <summary>
        /// Folder in the pack with files that replace those of the agent before the check. At most 10,000 characters.
        /// </summary>
        public string? Overlay
        {
            get { return _Overlay; }
            set { _Overlay = TestLimits.Value(value); }
        }

        /// <summary>
        /// Commands that must succeed. At most 1,000.
        /// </summary>
        public List<PackCommandLine>? Commands
        {
            get { return _Commands; }
            set { _Commands = TestLimits.Items(value); }
        }

        /// <summary>
        /// Mistakes that the tests of the agent must find. At most 1,000.
        /// </summary>
        public List<PackMistake>? Mutants
        {
            get { return _Mutants; }
            set { _Mutants = TestLimits.Items(value); }
        }

        /// <summary>
        /// Files that must be equal byte for byte. At most 1,000.
        /// </summary>
        public List<PackFilePair>? Files
        {
            get { return _Files; }
            set { _Files = TestLimits.Items(value); }
        }

        /// <summary>
        /// Findings that the answer must name. At most 1,000.
        /// </summary>
        public List<PackFinding>? Seeded
        {
            get { return _Seeded; }
            set { _Seeded = TestLimits.Items(value); }
        }

        /// <summary>
        /// How many findings it must name, 0 to 1,000. Null means all.
        /// </summary>
        public int? MinMatched
        {
            get { return _MinMatched; }
            set { _MinMatched = Require.Range(value, 0, 1000); }
        }

        /// <summary>
        /// Wrong findings that are allowed, 0 to 1,000. Default 0.
        /// </summary>
        public int? MaxFalsePositives
        {
            get { return _MaxFalsePositives; }
            set { _MaxFalsePositives = Require.Range(value, 0, 1000); }
        }

        /// <summary>
        /// Whether a finding counts anywhere in the answer, not only in an entry of a list. Default false.
        /// </summary>
        public bool? MatchAnywhere { get; set; }

        /// <summary>
        /// Headings under which findings are looked for. Without any, the whole answer counts. At most 1,000.
        /// </summary>
        public List<string>? FindingSections
        {
            get { return _FindingSections; }
            set { _FindingSections = TestLimits.Texts(value, TestLimits.MaxText); }
        }

        /// <summary>
        /// Verdicts that count as right. At most 1,000.
        /// </summary>
        public List<string>? ExpectedVerdicts
        {
            get { return _ExpectedVerdicts; }
            set { _ExpectedVerdicts = TestLimits.Texts(value, TestLimits.MaxText); }
        }

        /// <summary>
        /// Word before the verdict. Default <c>VERDICT</c>. At most 256 characters.
        /// </summary>
        public string? VerdictTag
        {
            get { return _VerdictTag; }
            set { _VerdictTag = TestLimits.Name(value); }
        }

        /// <summary>
        /// Name of a reader of the host that finds the verdict instead. At most 256 characters.
        /// </summary>
        public string? VerdictReader
        {
            get { return _VerdictReader; }
            set { _VerdictReader = TestLimits.Name(value); }
        }

        /// <summary>
        /// Text file of the pack with the questions for the judge. At most 10,000 characters.
        /// </summary>
        public string? Rubric
        {
            get { return _Rubric; }
            set { _Rubric = TestLimits.Value(value); }
        }

        /// <summary>
        /// Form that the answer must have, as text of a JSON Schema. At most 1,000,000 characters.
        /// </summary>
        public string? OutputSchemaJson
        {
            get { return _OutputSchemaJson; }
            set { _OutputSchemaJson = TestLimits.Text(value); }
        }

        /// <summary>
        /// Name of a form that the host knows, instead of <c>outputSchemaJson</c>. At most 256 characters.
        /// </summary>
        public string? OutputSchemaName
        {
            get { return _OutputSchemaName; }
            set { _OutputSchemaName = TestLimits.Name(value); }
        }
    }
}
