namespace Waffle.Server.Core.Responses
{
    using System.Collections.Generic;
    using Waffle.Server.Core.Authoring;

    /// <summary>
    /// Regular expressions, explained by examples.
    /// </summary>
    public class TestPatternResponse
    {
        private List<TestPattern> _Patterns = new List<TestPattern>();

        /// <summary>
        /// The different patterns of the request, in order.
        /// </summary>
        public List<TestPattern> Patterns
        {
            get { return _Patterns; }
            set { _Patterns = Require.NoNulls(value); }
        }
    }
}
