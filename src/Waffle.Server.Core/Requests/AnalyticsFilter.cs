namespace Waffle.Server.Core.Requests
{
    /// <summary>
    /// Filter and paging for analytics. <c>createdAfterUtc</c> and <c>createdBeforeUtc</c> limit the time the runs were stored.
    /// </summary>
    public class AnalyticsFilter : EnumerationQuery
    {
        private string? _SubjectId = null;
        private string? _Model = null;
        private string? _Dimension = null;
        private string? _GroupBy = null;

        /// <summary>
        /// Only runs of this subject.
        /// </summary>
        public string? SubjectId
        {
            get { return _SubjectId; }
            set { _SubjectId = Require.MaxLength(value, 512); }
        }

        /// <summary>
        /// Only runs of this model.
        /// </summary>
        public string? Model
        {
            get { return _Model; }
            set { _Model = Require.MaxLength(value, 512); }
        }

        /// <summary>
        /// Only this dimension. For scores, errors, the leaderboard and the profiles of models.
        /// </summary>
        public string? Dimension
        {
            get { return _Dimension; }
            set { _Dimension = Require.MaxLength(value, 512); }
        }

        /// <summary>
        /// <c>model</c> (default) or <c>day</c>. For usage.
        /// </summary>
        public string? GroupBy
        {
            get { return _GroupBy; }
            set { _GroupBy = Require.MaxLength(value, 512); }
        }
    }
}
