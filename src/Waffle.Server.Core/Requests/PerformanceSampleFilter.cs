namespace Waffle.Server.Core.Requests
{
    using Waffle.Server.Core.Database;

    /// <summary>
    /// Filter and paging for performance samples.
    /// </summary>
    public class PerformanceSampleFilter : EnumerationQuery
    {
        private string? _Probe = null;
        private string? _Workload = null;
        private string? _Status = null;

        /// <summary>
        /// Only records with this value: <c>latency</c>, <c>throughput</c>, <c>inputScaling</c>, <c>concurrency</c> or <c>contextWindow</c>.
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
        /// Only records with this value: whether it is a warm-up, left out of the statistics.
        /// </summary>
        public bool? Warmup { get; set; }

        /// <summary>
        /// Only records with this value: <c>succeeded</c> or <c>failed</c>.
        /// </summary>
        public string? Status
        {
            get { return _Status; }
            set { _Status = Require.MaxLength(value, 512); }
        }

        /// <inheritdoc />
        protected internal override void AddConditions(SqlConditions conditions)
        {
            Require.NotNull(conditions, nameof(conditions));
            conditions.Equal("probe", Probe);
            conditions.Equal("workload", Workload);
            conditions.Equal("warmup", Warmup);
            conditions.Equal("status", Status);
        }
    }
}
