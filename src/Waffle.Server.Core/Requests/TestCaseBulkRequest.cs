namespace Waffle.Server.Core.Requests
{
    using System.Collections.Generic;
    using Waffle.Server.Core.Authoring;
    using Waffle.Server.Core.Enums;

    /// <summary>
    /// Action on several cases of a test. It is done for all of them or for none.
    /// </summary>
    public class TestCaseBulkRequest
    {
        private string? _TestHash = null;
        private List<string>? _Keys = null;
        private TestCaseActionEnum? _Action = null;

        /// <summary>
        /// <c>testHash</c> of the test as you read it. Required. A test that changed since answers <c>conflict</c>. At most 256 characters.
        /// </summary>
        public string? TestHash
        {
            get { return _TestHash; }
            set { _TestHash = TestLimits.Name(value); }
        }

        /// <summary>
        /// Keys of the cases, at most 200. Required.
        /// </summary>
        public List<string>? Keys
        {
            get { return _Keys; }
            set { _Keys = TestLimits.Texts(value, TestLimits.MaxName, 200); }
        }

        /// <summary>
        /// What to do. Required.
        /// </summary>
        public TestCaseActionEnum? Action
        {
            get { return _Action; }
            set { _Action = Require.Defined(value); }
        }

        /// <summary>
        /// Seed of the generated cases that <c>duplicate</c> writes out. Default 1. Any value is valid.
        /// </summary>
        public int? Seed { get; set; }
    }
}
