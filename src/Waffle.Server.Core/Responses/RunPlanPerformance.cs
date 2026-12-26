namespace Waffle.Server.Core.Responses
{
    using System.Collections.Generic;

    /// <summary>
    /// What the performance step of a run would send.
    /// </summary>
    public class RunPlanPerformance
    {
        private long _EstimatedRequests = 0;
        private long _EstimatedInputTokens = 0;
        private long _EstimatedOutputTokens = 0;
        private decimal? _EstimatedCostUsd = null;
        private List<RunPlanWorkload> _Workloads = new List<RunPlanWorkload>();

        /// <summary>
        /// Requests before retries. Minimum 0.
        /// </summary>
        public long EstimatedRequests
        {
            get { return _EstimatedRequests; }
            set { _EstimatedRequests = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Input tokens. Minimum 0.
        /// </summary>
        public long EstimatedInputTokens
        {
            get { return _EstimatedInputTokens; }
            set { _EstimatedInputTokens = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Most output tokens. Minimum 0.
        /// </summary>
        public long EstimatedOutputTokens
        {
            get { return _EstimatedOutputTokens; }
            set { _EstimatedOutputTokens = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Most cost in US dollars, when the subject has prices. Minimum 0.
        /// </summary>
        public decimal? EstimatedCostUsd
        {
            get { return _EstimatedCostUsd; }
            set { _EstimatedCostUsd = Require.Money(value); }
        }

        /// <summary>
        /// What is measured.
        /// </summary>
        public List<RunPlanWorkload> Workloads
        {
            get { return _Workloads; }
            set { _Workloads = Require.NoNulls(value); }
        }
    }
}
