namespace Waffle.Server.Core.Requests
{
    using System.Collections.Generic;
    using Waffle.Server.Core.Authoring;

    /// <summary>
    /// Change of a test as a whole. The text of a written test is changed with <c>TestRequest</c>.
    /// </summary>
    public class TestChangeRequest
    {
        private string? _TestHash = null;
        private string? _Description = null;
        private List<TestOptionValue>? _Options = null;

        /// <summary>
        /// <c>testHash</c> of the test as you read it. Required. A test that changed since answers <c>conflict</c>. At most 256 characters.
        /// </summary>
        public string? TestHash
        {
            get { return _TestHash; }
            set { _TestHash = TestLimits.Name(value); }
        }

        /// <summary>
        /// Whether runs use the test. Null keeps it.
        /// </summary>
        public bool? Enabled { get; set; }

        /// <summary>
        /// Whether only the written cases run. Null keeps it. Needs at least one written case.
        /// </summary>
        public bool? CasesOnly { get; set; }

        /// <summary>
        /// What the test finds out. Null keeps it, and an empty text removes it. At most 10,000 characters.
        /// </summary>
        public string? Description
        {
            get { return _Description; }
            set { _Description = TestLimits.Value(value); }
        }

        /// <summary>
        /// Options to change, at most 100. Others keep their value.
        /// </summary>
        public List<TestOptionValue>? Options
        {
            get { return _Options; }
            set { _Options = TestLimits.Items(value, 100); }
        }
    }
}
