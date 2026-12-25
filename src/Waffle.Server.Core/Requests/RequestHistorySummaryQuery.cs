namespace Waffle.Server.Core.Requests
{
    using System;

    /// <summary>
    /// Range and filter of a request history summary.
    /// </summary>
    public class RequestHistorySummaryQuery
    {
        private DateTime? _FromUtc = null;
        private DateTime? _ToUtc = null;
        private int? _BucketMinutes = null;
        private string? _Method = null;
        private int? _StatusCode = null;
        private string? _UserId = null;
        private string? _Search = null;

        /// <summary>
        /// Start. Default: 24 hours before <c>toUtc</c>.
        /// </summary>
        public DateTime? FromUtc
        {
            get { return _FromUtc; }
            set { _FromUtc = Require.Utc(value); }
        }

        /// <summary>
        /// End. Default: now.
        /// </summary>
        public DateTime? ToUtc
        {
            get { return _ToUtc; }
            set { _ToUtc = Require.Utc(value); }
        }

        /// <summary>
        /// Bucket length, 1 to 1440. Default 15. Minimum 1, maximum 1440.
        /// </summary>
        public int? BucketMinutes
        {
            get { return _BucketMinutes; }
            set { _BucketMinutes = Require.Range(value, 1, 1440); }
        }

        /// <summary>
        /// Only this HTTP method.
        /// </summary>
        public string? Method
        {
            get { return _Method; }
            set { _Method = Require.MaxLength(value, 512); }
        }

        /// <summary>
        /// Only this status.
        /// </summary>
        public int? StatusCode
        {
            get { return _StatusCode; }
            set { _StatusCode = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Only this user.
        /// </summary>
        public string? UserId
        {
            get { return _UserId; }
            set { _UserId = Require.MaxLength(value, 512); }
        }

        /// <summary>
        /// Text in the path.
        /// </summary>
        public string? Search
        {
            get { return _Search; }
            set { _Search = Require.MaxLength(value, 512); }
        }
    }
}
