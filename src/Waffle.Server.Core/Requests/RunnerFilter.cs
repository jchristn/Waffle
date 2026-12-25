namespace Waffle.Server.Core.Requests
{
    using Waffle.Server.Core.Database;
    using Waffle.Server.Core.Enums;

    /// <summary>
    /// Filter and paging for runners.
    /// </summary>
    public class RunnerFilter : EnumerationQuery
    {
        private RunnerStateEnum? _State = null;

        /// <summary>
        /// Only records with this value: link state.
        /// </summary>
        public RunnerStateEnum? State
        {
            get { return _State; }
            set { _State = Require.Defined(value); }
        }

        /// <inheritdoc />
        protected internal override void AddConditions(SqlConditions conditions)
        {
            Require.NotNull(conditions, nameof(conditions));
            conditions.Equal("state", State);
        }
    }
}
