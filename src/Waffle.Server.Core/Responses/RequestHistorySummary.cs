namespace Waffle.Server.Core.Responses
{
    using System.Collections.Generic;

    /// <summary>
    /// Requests over time.
    /// </summary>
    public class RequestHistorySummary
    {
        private long _TotalCount = 0;
        private long _TotalSuccess = 0;
        private long _TotalFailure = 0;
        private double _AverageDurationMs = 0;
        private List<RequestHistoryBucket> _Buckets = new List<RequestHistoryBucket>();

        /// <summary>
        /// Requests.
        /// </summary>
        public long TotalCount
        {
            get { return _TotalCount; }
            set { _TotalCount = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Responses below 400.
        /// </summary>
        public long TotalSuccess
        {
            get { return _TotalSuccess; }
            set { _TotalSuccess = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Responses of 400 and above.
        /// </summary>
        public long TotalFailure
        {
            get { return _TotalFailure; }
            set { _TotalFailure = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Mean duration.
        /// </summary>
        public double AverageDurationMs
        {
            get { return _AverageDurationMs; }
            set { _AverageDurationMs = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Every bucket of the range, at most 1,000.
        /// </summary>
        public List<RequestHistoryBucket> Buckets
        {
            get { return _Buckets; }
            set { _Buckets = Require.NoNulls(value); }
        }
    }
}
