namespace Waffle.Server.Core.Requests
{
    using Waffle.Server.Core.Database;

    /// <summary>
    /// Filter and paging for baselines.
    /// </summary>
    public class BaselineFilter : EnumerationQuery
    {
        private string? _RunId = null;
        private string? _SubjectId = null;

        /// <summary>
        /// Only records with this value: run.
        /// </summary>
        public string? RunId
        {
            get { return _RunId; }
            set { _RunId = Require.MaxLength(value, 512); }
        }

        /// <summary>
        /// Only records with this value: subject of the run.
        /// </summary>
        public string? SubjectId
        {
            get { return _SubjectId; }
            set { _SubjectId = Require.MaxLength(value, 512); }
        }

        /// <inheritdoc />
        protected internal override void AddConditions(SqlConditions conditions)
        {
            Require.NotNull(conditions, nameof(conditions));
            conditions.Equal("run_id", RunId);
            conditions.Equal("subject_id", SubjectId);
        }
    }
}
