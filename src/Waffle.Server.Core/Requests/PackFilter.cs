namespace Waffle.Server.Core.Requests
{
    using Waffle.Server.Core.Database;
    using Waffle.Server.Core.Enums;

    /// <summary>
    /// Filter and paging for packs.
    /// </summary>
    public class PackFilter : EnumerationQuery
    {
        private string? _Language = null;
        private PackOriginEnum? _Origin = null;

        /// <summary>
        /// Only records with this value: what the tasks are about.
        /// </summary>
        public string? Language
        {
            get { return _Language; }
            set { _Language = Require.MaxLength(value, 512); }
        }

        /// <summary>
        /// Only records with this value: whether validation passed.
        /// </summary>
        public bool? Valid { get; set; }

        /// <summary>
        /// Whose packs to list. Default <c>own</c>.
        /// </summary>
        public PackOriginEnum? Origin
        {
            get { return _Origin; }
            set { _Origin = Require.Defined(value); }
        }

        /// <inheritdoc />
        protected internal override void AddConditions(SqlConditions conditions)
        {
            Require.NotNull(conditions, nameof(conditions));
            conditions.Equal("language", Language);
            conditions.Equal("valid", Valid);
        }
    }
}
