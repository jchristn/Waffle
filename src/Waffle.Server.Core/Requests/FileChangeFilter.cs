namespace Waffle.Server.Core.Requests
{
    using Waffle.Server.Core.Database;

    /// <summary>
    /// Filter and paging for file changes.
    /// </summary>
    public class FileChangeFilter : EnumerationQuery
    {
        private string? _TrialId = null;
        private string? _Operation = null;

        /// <summary>
        /// Only records with this value: trial.
        /// </summary>
        public string? TrialId
        {
            get { return _TrialId; }
            set { _TrialId = Require.MaxLength(value, 512); }
        }

        /// <summary>
        /// Only records with this value: <c>created</c>, <c>modified</c> or <c>deleted</c>.
        /// </summary>
        public string? Operation
        {
            get { return _Operation; }
            set { _Operation = Require.MaxLength(value, 512); }
        }

        /// <inheritdoc />
        protected internal override void AddConditions(SqlConditions conditions)
        {
            Require.NotNull(conditions, nameof(conditions));
            conditions.Equal("trial_id", TrialId);
            conditions.Equal("operation", Operation);
        }
    }
}
