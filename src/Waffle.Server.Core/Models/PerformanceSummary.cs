namespace Waffle.Server.Core.Models
{
    using System;

    /// <summary>
    /// Statistics of one measurement.
    /// </summary>
    public class PerformanceSummary : IEntity
    {
        private string _Id = Ids.New(Ids.PerformanceSummary);
        private string _TenantId = "";
        private string _RunId = "";
        private int _Position = 0;
        private string _Probe = "";
        private string _Metric = "";
        private int _Concurrency = 0;
        private int _SampleCount = 0;
        private int _FailureCount = 0;
        private double? _Minimum = null;
        private double? _Median = null;
        private double? _Mean = null;
        private double? _Maximum = null;
        private double? _StandardDeviation = null;
        private double? _P95 = null;
        private double? _P99 = null;
        private DateTime _CreatedUtc = Require.Now();

        /// <summary>
        /// Record id with the prefix <c>psu_</c>.
        /// </summary>
        public string Id
        {
            get { return _Id; }
            set { _Id = Require.NotBlank(value); }
        }

        /// <summary>
        /// Tenant.
        /// </summary>
        public string TenantId
        {
            get { return _TenantId; }
            set { _TenantId = Require.NotBlank(value); }
        }

        /// <summary>
        /// Run.
        /// </summary>
        public string RunId
        {
            get { return _RunId; }
            set { _RunId = Require.NotBlank(value); }
        }

        /// <summary>
        /// Order.
        /// </summary>
        public int Position
        {
            get { return _Position; }
            set { _Position = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Probe.
        /// </summary>
        public string Probe
        {
            get { return _Probe; }
            set { _Probe = Require.NotBlank(value); }
        }

        /// <summary>
        /// Workload.
        /// </summary>
        public string? Workload { get; set; }

        /// <summary>
        /// Measurement.
        /// </summary>
        public string Metric
        {
            get { return _Metric; }
            set { _Metric = Require.NotBlank(value); }
        }

        /// <summary>
        /// Unit.
        /// </summary>
        public string? Unit { get; set; }

        /// <summary>
        /// Requests at the same time.
        /// </summary>
        public int Concurrency
        {
            get { return _Concurrency; }
            set { _Concurrency = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Samples, without warm-up.
        /// </summary>
        public int SampleCount
        {
            get { return _SampleCount; }
            set { _SampleCount = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Failed samples.
        /// </summary>
        public int FailureCount
        {
            get { return _FailureCount; }
            set { _FailureCount = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Minimum.
        /// </summary>
        public double? Minimum
        {
            get { return _Minimum; }
            set { _Minimum = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Median.
        /// </summary>
        public double? Median
        {
            get { return _Median; }
            set { _Median = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Mean.
        /// </summary>
        public double? Mean
        {
            get { return _Mean; }
            set { _Mean = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Maximum.
        /// </summary>
        public double? Maximum
        {
            get { return _Maximum; }
            set { _Maximum = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Standard deviation.
        /// </summary>
        public double? StandardDeviation
        {
            get { return _StandardDeviation; }
            set { _StandardDeviation = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// 95th percentile. Null below 20 samples.
        /// </summary>
        public double? P95
        {
            get { return _P95; }
            set { _P95 = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// 99th percentile. Null below 100 samples.
        /// </summary>
        public double? P99
        {
            get { return _P99; }
            set { _P99 = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// When the record was created.
        /// </summary>
        public DateTime CreatedUtc
        {
            get { return _CreatedUtc; }
            set { _CreatedUtc = Require.Utc(value); }
        }
    }
}
