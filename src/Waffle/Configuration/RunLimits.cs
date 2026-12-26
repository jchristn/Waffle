namespace Waffle.Configuration
{
    /// <summary>
    /// Usage limits for a run or a step. A request that could pass one is not sent; the run then stops and is incomplete.
    /// </summary>
    public class RunLimits
    {
        private long? _MaxTokens = null;
        private decimal? _MaxCostUsd = null;
        private long? _MaxRequests = null;

        /// <summary>
        /// Most input and output tokens in total, or null.
        /// Minimum 1, maximum 9000000000000000.
        /// </summary>
        public long? MaxTokens
        {
            get { return _MaxTokens; }
            set { _MaxTokens = (long?)RunSettingCatalog.Checked("limits.maxTokens", value); }
        }

        /// <summary>
        /// Most estimated cost in US dollars, or null.
        /// Minimum 0, maximum 1000000000.
        /// </summary>
        public decimal? MaxCostUsd
        {
            get { return _MaxCostUsd; }
            set { _MaxCostUsd = (decimal?)RunSettingCatalog.Checked("limits.maxCostUsd", value); }
        }

        /// <summary>
        /// Most requests, retries included, or null.
        /// Minimum 1, maximum 9000000000000000.
        /// </summary>
        public long? MaxRequests
        {
            get { return _MaxRequests; }
            set { _MaxRequests = (long?)RunSettingCatalog.Checked("limits.maxRequests", value); }
        }

        /// <summary>
        /// Whether the limits count the judge as well as the tested model, its cost at its own prices. With false they count
        /// only the tested model. Default null, which counts the judge unless a wider scope says otherwise.
        /// </summary>
        public bool? IncludeJudge { get; set; } = null;

        internal bool CountsJudge
        {
            get { return IncludeJudge ?? true; }
        }

        internal bool Any
        {
            get { return _MaxTokens != null || _MaxCostUsd != null || _MaxRequests != null; }
        }
    }
}
