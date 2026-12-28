namespace Waffle.Server.Core.Authoring
{
    using System.Collections.Generic;

    /// <summary>
    /// What a task pack says about itself, without its tasks. The names are those of <c>waffle-pack.json</c>.
    /// </summary>
    public class PackDefinition
    {
        private string? _Id = null;
        private string? _Name = null;
        private string? _Domain = null;
        private string? _Description = null;
        private Dictionary<string, string>? _Environment = null;
        private List<PackProgram>? _Toolchain = null;
        private List<string>? _Verdicts = null;

        /// <summary>
        /// Id of the pack in reports and run profiles: 1 to 64 lowercase letters, digits and dashes.
        /// </summary>
        public string? Id
        {
            get { return _Id; }
            set { _Id = TestLimits.Name(value); }
        }

        /// <summary>
        /// Name of the pack in reports. At most 10,000 characters.
        /// </summary>
        public string? Name
        {
            get { return _Name; }
            set { _Name = TestLimits.Value(value); }
        }

        /// <summary>
        /// What the tasks are about, such as <c>code</c>. At most 10,000 characters.
        /// </summary>
        public string? Domain
        {
            get { return _Domain; }
            set { _Domain = TestLimits.Value(value); }
        }

        /// <summary>
        /// What the pack tests. At most 1,000,000 characters.
        /// </summary>
        public string? Description
        {
            get { return _Description; }
            set { _Description = TestLimits.Text(value); }
        }

        /// <summary>
        /// Environment variables for every command, by name. At most 1,000.
        /// </summary>
        public Dictionary<string, string>? Environment
        {
            get { return _Environment; }
            set { _Environment = TestLimits.Map(value); }
        }

        /// <summary>
        /// Files that every task starts with.
        /// </summary>
        public PackStartFolder? Fixture { get; set; }

        /// <summary>
        /// Programs that the computer of the runner needs. At most 1,000.
        /// </summary>
        public List<PackProgram>? Toolchain
        {
            get { return _Toolchain; }
            set { _Toolchain = TestLimits.Items(value); }
        }

        /// <summary>
        /// Commands that must succeed on the untouched starting files.
        /// </summary>
        public PackCheckCommands? Checks { get; set; }

        /// <summary>
        /// Words that an answer may end with as its verdict. At most 1,000.
        /// </summary>
        public List<string>? Verdicts
        {
            get { return _Verdicts; }
            set { _Verdicts = TestLimits.Texts(value, TestLimits.MaxName); }
        }
    }
}
