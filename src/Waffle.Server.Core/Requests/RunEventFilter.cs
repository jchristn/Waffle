namespace Waffle.Server.Core.Requests
{
    using Waffle.Server.Core.Database;

    /// <summary>
    /// Filter and paging for run events.
    /// </summary>
    public class RunEventFilter : EnumerationQuery
    {
        private string? _Kind = null;
        private string? _Severity = null;

        /// <summary>
        /// Only records with this value: <c>state</c>, <c>retry</c>, <c>limit</c>, <c>pause</c>, <c>warning</c>, <c>error</c>, <c>linkLost</c> or <c>resumed</c>.
        /// </summary>
        public string? Kind
        {
            get { return _Kind; }
            set { _Kind = Require.MaxLength(value, 512); }
        }

        /// <summary>
        /// Only records with this value: <c>info</c>, <c>warning</c> or <c>error</c>.
        /// </summary>
        public string? Severity
        {
            get { return _Severity; }
            set { _Severity = Require.MaxLength(value, 512); }
        }

        /// <inheritdoc />
        protected internal override void AddConditions(SqlConditions conditions)
        {
            Require.NotNull(conditions, nameof(conditions));
            conditions.Equal("kind", Kind);
            conditions.Equal("severity", Severity);
        }
    }
}
