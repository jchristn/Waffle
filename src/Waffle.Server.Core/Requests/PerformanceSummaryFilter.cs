namespace Waffle.Server.Core.Requests
{
    using Waffle.Server.Core.Database;

    /// <summary>
    /// Filter and paging for performance summaries.
    /// </summary>
    public class PerformanceSummaryFilter : EnumerationQuery
    {
        private string? _Probe = null;
        private string? _Workload = null;
        private string? _Metric = null;

        /// <summary>
        /// Only records with this value: probe.
        /// </summary>
        public string? Probe
        {
            get { return _Probe; }
            set { _Probe = Require.MaxLength(value, 512); }
        }

        /// <summary>
        /// Only records with this value: workload.
        /// </summary>
        public string? Workload
        {
            get { return _Workload; }
            set { _Workload = Require.MaxLength(value, 512); }
        }

        /// <summary>
        /// Only records with this value: measurement.
        /// </summary>
        public string? Metric
        {
            get { return _Metric; }
            set { _Metric = Require.MaxLength(value, 512); }
        }

        /// <inheritdoc />
        protected internal override void AddConditions(SqlConditions conditions)
        {
            Require.NotNull(conditions, nameof(conditions));
            conditions.Equal("probe", Probe);
            conditions.Equal("workload", Workload);
            conditions.Equal("metric", Metric);
        }
    }
}
