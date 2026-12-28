namespace Waffle.Server.Core.Requests
{
    using Waffle.Server.Core.Authoring;

    /// <summary>
    /// Test to create or change.
    /// </summary>
    public class TestRequest
    {
        private string? _Name = null;
        private string? _SuiteHash = null;

        /// <summary>
        /// Name for a new test, from which the server makes the id. Required to create. Not used in a change. At most 128 characters.
        /// </summary>
        public string? Name
        {
            get { return _Name; }
            set { _Name = Require.MaxLength(value, 128); }
        }

        /// <summary>
        /// The whole test. A null field is left out of it. Required.
        /// </summary>
        public TestDefinition? Definition { get; set; }

        /// <summary>
        /// <c>suiteHash</c> of the test or <c>hash</c> of the suite as you read it. Required to change a test. A suite that changed since answers <c>conflict</c>. At most 256 characters.
        /// </summary>
        public string? SuiteHash
        {
            get { return _SuiteHash; }
            set { _SuiteHash = TestLimits.Name(value); }
        }
    }
}
