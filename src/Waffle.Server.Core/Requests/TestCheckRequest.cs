namespace Waffle.Server.Core.Requests
{
    using Waffle.Server.Core.Authoring;

    /// <summary>
    /// Test to try without storing it.
    /// </summary>
    public class TestCheckRequest
    {
        private string? _SuiteId = null;
        private string? _Reply = null;
        private int? _Example = null;

        /// <summary>
        /// The whole test. Without an <c>id</c> it is checked under a name of its own. Required.
        /// </summary>
        public TestDefinition? Definition { get; set; }

        /// <summary>
        /// Stored suite the test is in or will be in, whose phrase lists and files it can use. At most 512 characters.
        /// </summary>
        public string? SuiteId
        {
            get { return _SuiteId; }
            set { _SuiteId = Require.MaxLength(value, 512); }
        }

        /// <summary>
        /// Seed of the examples. Default 1. Any value is valid.
        /// </summary>
        public int? Seed { get; set; }

        /// <summary>
        /// A reply to grade. Only for a test with one turn and no tools. An empty text is a reply too. At most 1,000,000 characters.
        /// </summary>
        public string? Reply
        {
            get { return _Reply; }
            set { _Reply = TestLimits.Text(value); }
        }

        /// <summary>
        /// Example that the reply answers, from 0 to 4. Default 0.
        /// </summary>
        public int? Example
        {
            get { return _Example; }
            set { _Example = Require.Range(value, 0, 4); }
        }

        /// <summary>
        /// A case to try instead of the test. <c>definition</c> then gives only its dimension, sub-dimension, <c>kind</c> and <c>requires</c>, and the places in <c>problems</c> start with <c>case</c>.
        /// </summary>
        public TestCaseDefinition? Case { get; set; }
    }
}
