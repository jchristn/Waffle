namespace Waffle.Server.Core.Authoring
{
    using System.Collections.Generic;

    /// <summary>
    /// A task of a pack. The names are those of <c>waffle-pack.json</c>.
    /// </summary>
    public class PackTaskDefinition
    {
        private string? _Id = null;
        private string? _Title = null;
        private Dictionary<string, string>? _Labels = null;
        private string? _Difficulty = null;
        private string? _System = null;
        private string? _Prompt = null;
        private List<string>? _Attachments = null;
        private string? _Setup = null;
        private List<string>? _Toolchain = null;
        private int? _TimeoutSeconds = null;

        /// <summary>
        /// Task id: 1 to 64 lowercase letters, digits and dashes. Without one the server makes it from the title. It cannot change later.
        /// </summary>
        public string? Id
        {
            get { return _Id; }
            set { _Id = TestLimits.Name(value); }
        }

        /// <summary>
        /// Title. At most 10,000 characters.
        /// </summary>
        public string? Title
        {
            get { return _Title; }
            set { _Title = TestLimits.Value(value); }
        }

        /// <summary>
        /// Labels by name. At most 1,000.
        /// </summary>
        public Dictionary<string, string>? Labels
        {
            get { return _Labels; }
            set { _Labels = TestLimits.Map(value); }
        }

        /// <summary>
        /// How hard the task is, in own words. At most 10,000 characters.
        /// </summary>
        public string? Difficulty
        {
            get { return _Difficulty; }
            set { _Difficulty = TestLimits.Value(value); }
        }

        /// <summary>
        /// System prompt. At most 1,000,000 characters.
        /// </summary>
        public string? System
        {
            get { return _System; }
            set { _System = TestLimits.Text(value); }
        }

        /// <summary>
        /// What the agent is asked. At most 1,000,000 characters.
        /// </summary>
        public string? Prompt
        {
            get { return _Prompt; }
            set { _Prompt = TestLimits.Text(value); }
        }

        /// <summary>
        /// Text files of the pack whose content is added to the prompt. At most 1,000.
        /// </summary>
        public List<string>? Attachments
        {
            get { return _Attachments; }
            set { _Attachments = TestLimits.Texts(value, TestLimits.MaxValue); }
        }

        /// <summary>
        /// Folder in the pack with files that this task adds to the starting files. At most 10,000 characters.
        /// </summary>
        public string? Setup
        {
            get { return _Setup; }
            set { _Setup = TestLimits.Value(value); }
        }

        /// <summary>
        /// Names of the programs that the task needs. Null means every program of the pack, and an empty list none.
        /// </summary>
        public List<string>? Toolchain
        {
            get { return _Toolchain; }
            set { _Toolchain = TestLimits.Texts(value, TestLimits.MaxName); }
        }

        /// <summary>
        /// Longest time for the agent in seconds, 1 to 86,400. Null takes the limit of the run.
        /// </summary>
        public int? TimeoutSeconds
        {
            get { return _TimeoutSeconds; }
            set { _TimeoutSeconds = Require.Range(value, 1, 86400); }
        }

        /// <summary>
        /// How the work is checked.
        /// </summary>
        public PackTaskCheck? Grader { get; set; }

        /// <summary>
        /// A solution that passes the check.
        /// </summary>
        public PackSolution? Reference { get; set; }
    }
}
