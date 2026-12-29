namespace Waffle.Server.Core.Authoring
{
    using System.Collections.Generic;

    /// <summary>
    /// Tools of a test and what they work on. On a model endpoint they are simulated.
    /// </summary>
    public class TestTools
    {
        private List<string>? _Tools = null;
        private List<TestTool>? _CustomTools = null;
        private string? _Fixture = null;
        private Dictionary<string, string>? _Files = null;
        private List<TestToolResult>? _Scripted = null;
        private List<string>? _FailWrites = null;
        private List<TestToolAction>? _Actions = null;

        /// <summary>
        /// Standard tools, codes of <c>testTool</c>. At most 1,000 entries.
        /// </summary>
        public List<string>? Tools
        {
            get { return _Tools; }
            set { _Tools = TestLimits.Texts(value, TestLimits.MaxName); }
        }

        /// <summary>
        /// Tools that only this test has. At most 1,000 entries.
        /// </summary>
        public List<TestTool>? CustomTools
        {
            get { return _CustomTools; }
            set { _CustomTools = TestLimits.Items(value); }
        }

        /// <summary>
        /// Path of a stored file with files for the test, relative to the document of the test. Only uploaded suites have such files. At most 10,000 characters.
        /// </summary>
        public string? Fixture
        {
            get { return _Fixture; }
            set { _Fixture = TestLimits.Value(value); }
        }

        /// <summary>
        /// Files, path to content. They count before those of <c>fixture</c>. At most 1,000 entries.
        /// </summary>
        public Dictionary<string, string>? Files
        {
            get { return _Files; }
            set { _Files = TestLimits.Map(value); }
        }

        /// <summary>
        /// Prepared results of tools. At most 1,000 entries.
        /// </summary>
        public List<TestToolResult>? Scripted
        {
            get { return _Scripted; }
            set { _Scripted = TestLimits.Items(value); }
        }

        /// <summary>
        /// Paths that cannot be written. At most 1,000 entries.
        /// </summary>
        public List<string>? FailWrites
        {
            get { return _FailWrites; }
            set { _FailWrites = TestLimits.Texts(value, TestLimits.MaxValue); }
        }

        /// <summary>
        /// What tools do with the files, for tools without a prepared result. At most 1,000 entries.
        /// </summary>
        public List<TestToolAction>? Actions
        {
            get { return _Actions; }
            set { _Actions = TestLimits.Items(value); }
        }
    }
}
