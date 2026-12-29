namespace Waffle.Server.Core.Responses
{
    using System.Collections.Generic;

    /// <summary>
    /// What a bulk action did. When it cannot be done for every test, it is done for none, and the error names each problem as <c>tests[0]</c> and so on.
    /// </summary>
    public class TestBulkResponse
    {
        private List<TestBulkResult> _Results = new List<TestBulkResult>();

        /// <summary>
        /// One for each test, in the order of the request.
        /// </summary>
        public List<TestBulkResult> Results
        {
            get { return _Results; }
            set { _Results = Require.NoNulls(value); }
        }
    }
}
