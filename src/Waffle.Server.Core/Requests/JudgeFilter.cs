namespace Waffle.Server.Core.Requests
{
    using Waffle.Server.Core.Database;

    /// <summary>
    /// Filter and paging for judges.
    /// </summary>
    public class JudgeFilter : EnumerationQuery
    {
        private string? _SubjectId = null;

        /// <summary>
        /// Only records with this value: subject that answers judge requests.
        /// </summary>
        public string? SubjectId
        {
            get { return _SubjectId; }
            set { _SubjectId = Require.MaxLength(value, 512); }
        }

        /// <summary>
        /// Only records with this value: whether it can be used in new runs.
        /// </summary>
        public bool? Active { get; set; }

        /// <inheritdoc />
        protected internal override void AddConditions(SqlConditions conditions)
        {
            Require.NotNull(conditions, nameof(conditions));
            conditions.Equal("subject_id", SubjectId);
            conditions.Equal("active", Active);
        }
    }
}
