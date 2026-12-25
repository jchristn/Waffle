namespace Waffle.Server.Core.Requests
{
    using Waffle.Server.Core.Database;

    /// <summary>
    /// Filter and paging for run dimensions.
    /// </summary>
    public class RunDimensionFilter : EnumerationQuery
    {
        private string? _Dimension = null;
        private string? _Confidence = null;

        /// <summary>
        /// Only records with this value: dimension id.
        /// </summary>
        public string? Dimension
        {
            get { return _Dimension; }
            set { _Dimension = Require.MaxLength(value, 512); }
        }

        /// <summary>
        /// Only records with this value: <c>high</c>, <c>medium</c>, <c>low</c> or <c>insufficient</c>.
        /// </summary>
        public string? Confidence
        {
            get { return _Confidence; }
            set { _Confidence = Require.MaxLength(value, 512); }
        }

        /// <inheritdoc />
        protected internal override void AddConditions(SqlConditions conditions)
        {
            Require.NotNull(conditions, nameof(conditions));
            conditions.Equal("dimension", Dimension);
            conditions.Equal("confidence", Confidence);
        }
    }
}
