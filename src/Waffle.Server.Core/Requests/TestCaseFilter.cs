namespace Waffle.Server.Core.Requests
{
    using Waffle.Server.Core.Enums;

    /// <summary>
    /// Filter and paging for the cases of a test. <c>search</c> looks at the key, the name, the messages and the correct answers.
    /// </summary>
    public class TestCaseFilter : EnumerationQuery
    {
        private TestCaseOriginEnum? _Origin = null;

        /// <summary>
        /// Seed of the generated cases. Default 1. Any value is valid.
        /// </summary>
        public int? Seed { get; set; }

        /// <summary>
        /// Only cases of this origin.
        /// </summary>
        public TestCaseOriginEnum? Origin
        {
            get { return _Origin; }
            set { _Origin = Require.Defined(value); }
        }

        /// <summary>
        /// Only cases that are on, or only those that are off.
        /// </summary>
        public bool? Enabled { get; set; }
    }
}
