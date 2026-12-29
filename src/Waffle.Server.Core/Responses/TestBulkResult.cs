namespace Waffle.Server.Core.Responses
{
    using System.Text.Json;

    /// <summary>
    /// What a bulk action did with one test.
    /// </summary>
    public class TestBulkResult
    {
        private string _SuiteId = "";
        private string _Id = "";
        private JsonElement? _Undo = null;

        /// <summary>
        /// Suite of the request.
        /// </summary>
        public string SuiteId
        {
            get { return _SuiteId; }
            set { _SuiteId = value ?? ""; }
        }

        /// <summary>
        /// Test of the request.
        /// </summary>
        public string Id
        {
            get { return _Id; }
            set { _Id = value ?? ""; }
        }

        /// <summary>
        /// Whether anything is different now. False for a test that was already so.
        /// </summary>
        public bool Changed { get; set; }

        /// <summary>
        /// Suite that the copy, the moved test or the one put back is in.
        /// </summary>
        public string? NewSuiteId { get; set; }

        /// <summary>
        /// Its test id there. When it differs from <c>id</c>, the old one was taken.
        /// </summary>
        public string? NewId { get; set; }

        /// <summary>
        /// Hash of the test after the change. Null when it is gone.
        /// </summary>
        public string? TestHash { get; set; }

        /// <summary>
        /// What was deleted or restored. Send it back unchanged with the action <c>putBack</c>.
        /// </summary>
        public JsonElement? Undo
        {
            get { return _Undo; }
            set { _Undo = Require.Json(value); }
        }
    }
}
