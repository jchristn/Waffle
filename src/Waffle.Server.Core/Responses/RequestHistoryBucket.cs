namespace Waffle.Server.Core.Responses
{
    using System;

    /// <summary>
    /// Requests in one time bucket.
    /// </summary>
    public class RequestHistoryBucket
    {
        private DateTime _BucketStartUtc = Require.Now();
        private DateTime _BucketEndUtc = Require.Now();
        private long _SuccessCount = 0;
        private long _FailureCount = 0;
        private double _AverageDurationMs = 0;

        /// <summary>
        /// Start.
        /// </summary>
        public DateTime BucketStartUtc
        {
            get { return _BucketStartUtc; }
            set { _BucketStartUtc = Require.Utc(value); }
        }

        /// <summary>
        /// End.
        /// </summary>
        public DateTime BucketEndUtc
        {
            get { return _BucketEndUtc; }
            set { _BucketEndUtc = Require.Utc(value); }
        }

        /// <summary>
        /// Responses below 400.
        /// </summary>
        public long SuccessCount
        {
            get { return _SuccessCount; }
            set { _SuccessCount = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Responses of 400 and above.
        /// </summary>
        public long FailureCount
        {
            get { return _FailureCount; }
            set { _FailureCount = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Mean duration.
        /// </summary>
        public double AverageDurationMs
        {
            get { return _AverageDurationMs; }
            set { _AverageDurationMs = Require.AtLeastZero(value); }
        }
    }
}
