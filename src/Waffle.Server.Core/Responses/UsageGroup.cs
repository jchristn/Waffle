namespace Waffle.Server.Core.Responses
{
    /// <summary>
    /// Usage of one group.
    /// </summary>
    public class UsageGroup
    {
        private string _Key = "";
        private long _Runs = 0;
        private long _Trials = 0;
        private long _Requests = 0;
        private long _InputTokens = 0;
        private long _OutputTokens = 0;
        private decimal? _CostUsd = null;
        private long _MeasurementRequests = 0;
        private long _MeasurementInputTokens = 0;
        private long _MeasurementOutputTokens = 0;
        private decimal? _MeasurementCostUsd = null;
        private long _PricedRuns = 0;
        private long _UnpricedRuns = 0;

        /// <summary>
        /// Dimension, template, purpose, model or day.
        /// </summary>
        public string Key
        {
            get { return _Key; }
            set { _Key = value ?? ""; }
        }

        /// <summary>
        /// Runs.
        /// </summary>
        public long Runs
        {
            get { return _Runs; }
            set { _Runs = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Trials.
        /// </summary>
        public long Trials
        {
            get { return _Trials; }
            set { _Trials = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Requests, also those of performance steps.
        /// </summary>
        public long Requests
        {
            get { return _Requests; }
            set { _Requests = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Input tokens, also those of performance steps.
        /// </summary>
        public long InputTokens
        {
            get { return _InputTokens; }
            set { _InputTokens = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Output tokens, also those of performance steps.
        /// </summary>
        public long OutputTokens
        {
            get { return _OutputTokens; }
            set { _OutputTokens = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Estimated cost in US dollars, also that of performance steps and of judging stored conversations again.
        /// </summary>
        public decimal? CostUsd
        {
            get { return _CostUsd; }
            set { _CostUsd = Require.Money(value); }
        }

        /// <summary>
        /// Those of the requests that belong to a performance step. Minimum 0. Default 0.
        /// </summary>
        public long MeasurementRequests
        {
            get { return _MeasurementRequests; }
            set { _MeasurementRequests = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Those of the input tokens that belong to a performance step. Minimum 0. Default 0.
        /// </summary>
        public long MeasurementInputTokens
        {
            get { return _MeasurementInputTokens; }
            set { _MeasurementInputTokens = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Those of the output tokens that belong to a performance step. Minimum 0. Default 0.
        /// </summary>
        public long MeasurementOutputTokens
        {
            get { return _MeasurementOutputTokens; }
            set { _MeasurementOutputTokens = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// The part of the cost that belongs to a performance step, or null when it is not known. Minimum 0. Default null.
        /// </summary>
        public decimal? MeasurementCostUsd
        {
            get { return _MeasurementCostUsd; }
            set { _MeasurementCostUsd = Require.Money(value); }
        }

        /// <summary>
        /// Runs with a known cost, which <see cref="CostUsd"/> adds up. Minimum 0. Default 0.
        /// </summary>
        public long PricedRuns
        {
            get { return _PricedRuns; }
            set { _PricedRuns = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Runs that used tokens but have no cost, because their subject has no prices. <see cref="CostUsd"/> leaves them out. Minimum 0. Default 0.
        /// </summary>
        public long UnpricedRuns
        {
            get { return _UnpricedRuns; }
            set { _UnpricedRuns = Require.AtLeastZero(value); }
        }
    }
}
