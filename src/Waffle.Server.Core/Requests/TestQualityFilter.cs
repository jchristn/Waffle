namespace Waffle.Server.Core.Requests
{
    /// <summary>
    /// Filter and paging for the quality of tests.
    /// </summary>
    public class TestQualityFilter : AnalyticsFilter
    {
        private string? _Template = null;
        private string? _Flag = null;

        /// <summary>
        /// Return the cases of this template instead of the templates.
        /// </summary>
        public string? Template
        {
            get { return _Template; }
            set { _Template = Require.MaxLength(value, 512); }
        }

        /// <summary>
        /// Only tests with this flag, from the list <c>testFlag</c>, or <c>review</c> for every template that needs a look.
        /// </summary>
        public string? Flag
        {
            get { return _Flag; }
            set { _Flag = Require.MaxLength(value, 512); }
        }
    }
}
