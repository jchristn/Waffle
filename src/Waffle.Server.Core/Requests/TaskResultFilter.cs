namespace Waffle.Server.Core.Requests
{
    using Waffle.Server.Core.Database;

    /// <summary>
    /// Filter and paging for task results.
    /// </summary>
    public class TaskResultFilter : EnumerationQuery
    {
        private string? _PackName = null;
        private string? _Task = null;
        private string? _Outcome = null;

        /// <summary>
        /// Only records with this value: pack.
        /// </summary>
        public string? PackName
        {
            get { return _PackName; }
            set { _PackName = Require.MaxLength(value, 512); }
        }

        /// <summary>
        /// Only records with this value: task id.
        /// </summary>
        public string? Task
        {
            get { return _Task; }
            set { _Task = Require.MaxLength(value, 512); }
        }

        /// <summary>
        /// Only records with this value: <c>passed</c>, <c>failed</c>, <c>couldNotRun</c> or <c>notGraded</c>.
        /// </summary>
        public string? Outcome
        {
            get { return _Outcome; }
            set { _Outcome = Require.MaxLength(value, 512); }
        }

        /// <inheritdoc />
        protected internal override void AddConditions(SqlConditions conditions)
        {
            Require.NotNull(conditions, nameof(conditions));
            conditions.Equal("pack_name", PackName);
            conditions.Equal("task", Task);
            conditions.Equal("outcome", Outcome);
        }
    }
}
