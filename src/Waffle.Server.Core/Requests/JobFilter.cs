namespace Waffle.Server.Core.Requests
{
    using Waffle.Server.Core.Database;
    using Waffle.Server.Core.Enums;

    /// <summary>
    /// Filter and paging for jobs.
    /// </summary>
    public class JobFilter : EnumerationQuery
    {
        private string? _Kind = null;
        private JobStateEnum? _State = null;
        private string? _RunId = null;

        /// <summary>
        /// Only records with this value: <c>import</c>, <c>export</c> or <c>retention</c>.
        /// </summary>
        public string? Kind
        {
            get { return _Kind; }
            set { _Kind = Require.MaxLength(value, 512); }
        }

        /// <summary>
        /// Only records with this value: state.
        /// </summary>
        public JobStateEnum? State
        {
            get { return _State; }
            set { _State = Require.Defined(value); }
        }

        /// <summary>
        /// Only records with this value: run it produced or works on.
        /// </summary>
        public string? RunId
        {
            get { return _RunId; }
            set { _RunId = Require.MaxLength(value, 512); }
        }

        /// <inheritdoc />
        protected internal override void AddConditions(SqlConditions conditions)
        {
            Require.NotNull(conditions, nameof(conditions));
            conditions.Equal("kind", Kind);
            conditions.Equal("state", State);
            conditions.Equal("run_id", RunId);
        }
    }
}
