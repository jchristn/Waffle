namespace Waffle.Server.Core.Requests
{
    using Waffle.Server.Core.Database;

    /// <summary>
    /// Filter and paging for workspace commands.
    /// </summary>
    public class WorkspaceCommandFilter : EnumerationQuery
    {
        private string? _TrialId = null;
        private string? _Executable = null;

        /// <summary>
        /// Only records with this value: trial.
        /// </summary>
        public string? TrialId
        {
            get { return _TrialId; }
            set { _TrialId = Require.MaxLength(value, 512); }
        }

        /// <summary>
        /// Only records with this value: executable.
        /// </summary>
        public string? Executable
        {
            get { return _Executable; }
            set { _Executable = Require.MaxLength(value, 512); }
        }

        /// <summary>
        /// Only records with this value: whether it was stopped by its time limit.
        /// </summary>
        public bool? TimedOut { get; set; }

        /// <inheritdoc />
        protected internal override void AddConditions(SqlConditions conditions)
        {
            Require.NotNull(conditions, nameof(conditions));
            conditions.Equal("trial_id", TrialId);
            conditions.Equal("executable", Executable);
            conditions.Equal("timed_out", TimedOut);
        }
    }
}
