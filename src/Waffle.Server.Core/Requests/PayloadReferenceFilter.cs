namespace Waffle.Server.Core.Requests
{
    using Waffle.Server.Core.Database;

    /// <summary>
    /// Filter and paging for payload references.
    /// </summary>
    public class PayloadReferenceFilter : EnumerationQuery
    {
        private string? _OwnerType = null;
        private string? _OwnerId = null;
        private string? _Field = null;

        /// <summary>
        /// Only records with this value: kind of record that uses it.
        /// </summary>
        public string? OwnerType
        {
            get { return _OwnerType; }
            set { _OwnerType = Require.MaxLength(value, 512); }
        }

        /// <summary>
        /// Only records with this value: record that uses it.
        /// </summary>
        public string? OwnerId
        {
            get { return _OwnerId; }
            set { _OwnerId = Require.MaxLength(value, 512); }
        }

        /// <summary>
        /// Only records with this value: field that holds it.
        /// </summary>
        public string? Field
        {
            get { return _Field; }
            set { _Field = Require.MaxLength(value, 512); }
        }

        /// <inheritdoc />
        protected internal override void AddConditions(SqlConditions conditions)
        {
            Require.NotNull(conditions, nameof(conditions));
            conditions.Equal("owner_type", OwnerType);
            conditions.Equal("owner_id", OwnerId);
            conditions.Equal("field", Field);
        }
    }
}
