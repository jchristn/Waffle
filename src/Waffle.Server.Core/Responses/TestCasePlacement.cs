namespace Waffle.Server.Core.Responses
{
    using Waffle.Server.Core.Authoring;

    /// <summary>
    /// A written case with its place in the test.
    /// </summary>
    public class TestCasePlacement
    {
        private int? _Position = null;
        private TestCaseDefinition _Definition = new TestCaseDefinition();

        /// <summary>
        /// Place among the written cases of the test, from 0. Null for the end. 0 to 500.
        /// </summary>
        public int? Position
        {
            get { return _Position; }
            set { _Position = Require.Range(value, 0, 500); }
        }

        /// <summary>
        /// The case.
        /// </summary>
        public TestCaseDefinition Definition
        {
            get { return _Definition; }
            set { _Definition = value ?? new TestCaseDefinition(); }
        }
    }
}
