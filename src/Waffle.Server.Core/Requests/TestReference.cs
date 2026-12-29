namespace Waffle.Server.Core.Requests
{
    using System.Text.Json;
    using Waffle.Server.Core.Authoring;

    /// <summary>
    /// A test for a bulk action.
    /// </summary>
    public class TestReference
    {
        private string? _SuiteId = null;
        private string? _Id = null;
        private string? _TestHash = null;
        private JsonElement? _Undo = null;

        /// <summary>
        /// Record id of the suite. Required. At most 512 characters.
        /// </summary>
        public string? SuiteId
        {
            get { return _SuiteId; }
            set { _SuiteId = Require.MaxLength(value, 512); }
        }

        /// <summary>
        /// Test id. Required. At most 256 characters.
        /// </summary>
        public string? Id
        {
            get { return _Id; }
            set { _Id = TestLimits.Name(value); }
        }

        /// <summary>
        /// <c>testHash</c> of the test as you read it. Required for every action but <c>copy</c> and <c>putBack</c>. At most 256 characters.
        /// </summary>
        public string? TestHash
        {
            get { return _TestHash; }
            set { _TestHash = TestLimits.Name(value); }
        }

        /// <summary>
        /// <c>putBack</c>: the <c>undo</c> of the answer, unchanged.
        /// </summary>
        public JsonElement? Undo
        {
            get { return _Undo; }
            set { _Undo = Require.Json(value); }
        }
    }
}
