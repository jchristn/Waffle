namespace Waffle.Server.Core.Requests
{
    using System.Collections.Generic;
    using Waffle.Server.Core.Authoring;

    /// <summary>
    /// Regular expressions to explain.
    /// </summary>
    public class TestPatternRequest
    {
        private List<string>? _Patterns = null;
        private string? _Sample = null;

        /// <summary>
        /// Patterns as a test writes them. At most 1,000 entries. Required.
        /// </summary>
        public List<string>? Patterns
        {
            get { return _Patterns; }
            set { _Patterns = TestLimits.Texts(value, TestLimits.MaxValue); }
        }

        /// <summary>
        /// Text to try them on. At most 1,000,000 characters.
        /// </summary>
        public string? Sample
        {
            get { return _Sample; }
            set { _Sample = TestLimits.Text(value); }
        }
    }
}
