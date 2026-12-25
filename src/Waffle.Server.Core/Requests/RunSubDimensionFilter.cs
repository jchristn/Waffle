namespace Waffle.Server.Core.Requests
{
    using Waffle.Server.Core.Database;

    /// <summary>
    /// Filter and paging for run subdimensions.
    /// </summary>
    public class RunSubDimensionFilter : EnumerationQuery
    {
        private string? _Dimension = null;
        private string? _SubDimension = null;

        /// <summary>
        /// Only records with this value: dimension id.
        /// </summary>
        public string? Dimension
        {
            get { return _Dimension; }
            set { _Dimension = Require.MaxLength(value, 512); }
        }

        /// <summary>
        /// Only records with this value: sub-dimension id.
        /// </summary>
        public string? SubDimension
        {
            get { return _SubDimension; }
            set { _SubDimension = Require.MaxLength(value, 512); }
        }

        /// <inheritdoc />
        protected internal override void AddConditions(SqlConditions conditions)
        {
            Require.NotNull(conditions, nameof(conditions));
            conditions.Equal("dimension", Dimension);
            conditions.Equal("sub_dimension", SubDimension);
        }
    }
}
