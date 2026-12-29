namespace Waffle.Server.Core.Requests
{
    using Waffle.Server.Core.Authoring;

    /// <summary>
    /// Change of one case.
    /// </summary>
    public class TestCaseUpdateRequest
    {
        private string? _TestHash = null;

        /// <summary>
        /// <c>testHash</c> of the test as you read it. Required. A test that changed since answers <c>conflict</c>. At most 256 characters.
        /// </summary>
        public string? TestHash
        {
            get { return _TestHash; }
            set { _TestHash = TestLimits.Name(value); }
        }

        /// <summary>
        /// The whole case. A null field is left out of it. Its <c>id</c> and <c>replaces</c> cannot change. Required.
        /// </summary>
        public TestCaseDefinition? Definition { get; set; }
    }
}
