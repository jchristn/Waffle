namespace Waffle.Server.Core.Requests
{
    using Waffle.Server.Core.Enums;

    /// <summary>
    /// Filter and paging for case templates.
    /// </summary>
    public class TemplateFilter : EnumerationQuery
    {
        private string? _SuiteId = null;
        private string? _Dimension = null;
        private string? _SubDimension = null;
        private string? _Kind = null;
        private TestOriginEnum? _Origin = null;
        private int? _MinCases = null;
        private int? _MaxCases = null;

        /// <summary>
        /// Stored suite to list, whatever <c>origin</c> says. Default: the suites of <c>origin</c>.
        /// </summary>
        public string? SuiteId
        {
            get { return _SuiteId; }
            set { _SuiteId = Require.MaxLength(value, 512); }
        }

        /// <summary>
        /// Only this dimension.
        /// </summary>
        public string? Dimension
        {
            get { return _Dimension; }
            set { _Dimension = Require.MaxLength(value, 512); }
        }

        /// <summary>
        /// Only this sub-dimension.
        /// </summary>
        public string? SubDimension
        {
            get { return _SubDimension; }
            set { _SubDimension = Require.MaxLength(value, 512); }
        }

        /// <summary>
        /// Only <c>trap</c>, <c>control</c> or <c>standard</c>.
        /// </summary>
        public string? Kind
        {
            get { return _Kind; }
            set { _Kind = Require.MaxLength(value, 512); }
        }

        /// <summary>
        /// Whose suites to list. Default <c>builtIn</c>.
        /// </summary>
        public TestOriginEnum? Origin
        {
            get { return _Origin; }
            set { _Origin = Require.Defined(value); }
        }

        /// <summary>
        /// Only tests that are on, or only those that are off.
        /// </summary>
        public bool? Enabled { get; set; }

        /// <summary>
        /// Only tests that the tenant changed, or only the others.
        /// </summary>
        public bool? Changed { get; set; }

        /// <summary>
        /// Only tests with at least this <c>caseCount</c>. 0 to 1,000,000.
        /// </summary>
        public int? MinCases
        {
            get { return _MinCases; }
            set { _MinCases = Require.Range(value, 0, 1000000); }
        }

        /// <summary>
        /// Only tests with at most this <c>caseCount</c>. 0 to 1,000,000.
        /// </summary>
        public int? MaxCases
        {
            get { return _MaxCases; }
            set { _MaxCases = Require.Range(value, 0, 1000000); }
        }
    }
}
