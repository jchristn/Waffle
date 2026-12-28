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
    }
}
