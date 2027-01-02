namespace Waffle.Server.Core.Requests
{
    /// <summary>
    /// Filter and paging for analytics. <c>createdAfterUtc</c> and <c>createdBeforeUtc</c> limit the time the runs were stored.
    /// </summary>
    public class AnalyticsFilter : EnumerationQuery
    {
        private string? _SubjectId = null;
        private string? _Model = null;
        private string? _Hardware = null;
        private string? _Dimension = null;
        private string? _GroupBy = null;
        private string? _Tests = null;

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
        /// Only runs whose model ran on this, such as <c>NVIDIA GB10</c>.
        /// </summary>
        public string? Hardware
        {
            get { return _Hardware; }
            set { _Hardware = Require.MaxLength(value, 512); }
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

        /// <summary>
        /// <c>original</c> (default), or a hash from the list of test sets: only runs with this version of the tests that ship with Waffle. For scores, the leaderboard, the profiles of models and the quality of tests. At most 512 characters.
        /// </summary>
        public string? Tests
        {
            get { return _Tests; }
            set { _Tests = Require.MaxLength(value, 512); }
        }
    }
}
