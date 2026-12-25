namespace Waffle.Server.Core.Requests
{
    using Waffle.Server.Core.Database;

    /// <summary>
    /// Filter and paging for packs.
    /// </summary>
    public class PackFilter : EnumerationQuery
    {
        private string? _Language = null;

        /// <summary>
        /// Only records with this value: toolchain or language from the pack.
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

        /// <inheritdoc />
        protected internal override void AddConditions(SqlConditions conditions)
        {
            Require.NotNull(conditions, nameof(conditions));
            conditions.Equal("language", Language);
            conditions.Equal("valid", Valid);
        }
    }
}
