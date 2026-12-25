namespace Waffle.Server.Core.Responses
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text.Json.Serialization;
    using Waffle.Server.Core.Errors;
    using Waffle.Server.Core.Requests;

    /// <summary>
    /// One page of a list.
    /// </summary>
    /// <typeparam name="T">Record type.</typeparam>
    public class EnumerationResult<T> where T : class
    {
        private int _MaxResults = 100;
        private long _Skip = 0;
        private long _TotalRecords = 0;
        private long _RecordsRemaining = 0;
        private double _TotalMs = 0;
        private List<T> _Objects = new List<T>();

        /// <summary>
        /// Always true; failures use the error shape.
        /// </summary>
        public bool Success { get; set; } = true;

        /// <summary>
        /// Page size used, 1 to 1,000.
        /// </summary>
        public int MaxResults
        {
            get { return _MaxResults; }
            set { _MaxResults = Math.Clamp(value, 1, EnumerationQuery.MaxPageSize); }
        }

        /// <summary>
        /// Records skipped, 0 or more.
        /// </summary>
        public long Skip
        {
            get { return _Skip; }
            set { _Skip = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Token for the next page. Null on the last page.
        /// </summary>
        public string? ContinuationToken { get; set; }

        /// <summary>
        /// Whether this is the last page.
        /// </summary>
        public bool EndOfResults { get; set; } = true;

        /// <summary>
        /// Records that match the filter, 0 or more.
        /// </summary>
        public long TotalRecords
        {
            get { return _TotalRecords; }
            set { _TotalRecords = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Matching records after this page, 0 or more.
        /// </summary>
        public long RecordsRemaining
        {
            get { return _RecordsRemaining; }
            set { _RecordsRemaining = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Server time for the page in milliseconds, 0 or more.
        /// </summary>
        public double TotalMs
        {
            get { return _TotalMs; }
            set { _TotalMs = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// The records.
        /// </summary>
        [JsonPropertyOrder(1)]
        public List<T> Objects
        {
            get { return _Objects; }
            set { _Objects = Require.NoNulls(value) ?? new List<T>(); }
        }

        /// <summary>
        /// Page through a list held in memory. Its continuation token is an offset, so the list must keep its order.
        /// </summary>
        /// <param name="all">Every matching record in order.</param>
        /// <param name="query">Paging.</param>
        /// <returns>Page.</returns>
        /// <exception cref="ServerException">The continuation token is not valid.</exception>
        public static EnumerationResult<T> FromList(IReadOnlyList<T> all, EnumerationQuery query)
        {
            Require.NotNull(all, nameof(all));
            Require.NotNull(query, nameof(query));
            int offset = query.Skip;
            if (query.ContinuationToken != null)
            {
                string text = query.ContinuationToken.StartsWith("o", StringComparison.Ordinal) ? query.ContinuationToken.Substring(1) : "";
                if (!Int32.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out offset)) throw new ServerException(ErrorCodes.InvalidContinuationToken, "The continuation token does not belong to this list.");
            }
            offset = Math.Min(offset, all.Count);
            List<T> page = all.Skip(offset).Take(query.MaxResults).ToList();
            int next = offset + page.Count;
            return new EnumerationResult<T>
            {
                MaxResults = query.MaxResults,
                Skip = query.ContinuationToken == null ? query.Skip : 0,
                ContinuationToken = next < all.Count ? "o" + next.ToString(CultureInfo.InvariantCulture) : null,
                EndOfResults = next >= all.Count,
                TotalRecords = all.Count,
                RecordsRemaining = all.Count - next,
                Objects = page
            };
        }
    }
}
