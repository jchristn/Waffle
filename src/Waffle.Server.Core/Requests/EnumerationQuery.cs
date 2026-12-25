namespace Waffle.Server.Core.Requests
{
    using System;
    using System.Text.Json.Serialization;
    using Waffle.Server.Core.Database;
    using Waffle.Server.Core.Enums;

    /// <summary>
    /// Paging, order and common filters of a list.
    /// </summary>
    public class EnumerationQuery
    {
        /// <summary>
        /// Largest page.
        /// </summary>
        public const int MaxPageSize = 1000;

        private int _MaxResults = 100;
        private int _Skip = 0;
        private string? _ContinuationToken = null;
        private EnumerationOrderEnum? _Ordering = null;
        private DateTime? _CreatedAfterUtc = null;
        private DateTime? _CreatedBeforeUtc = null;
        private string? _Search = null;

        /// <summary>
        /// Page size. Clamped to 1 to 1,000. Default 100.
        /// </summary>
        public int MaxResults
        {
            get { return _MaxResults; }
            set { _MaxResults = Math.Clamp(value, 1, MaxPageSize); }
        }

        /// <summary>
        /// Records to skip. Negative values become 0. Ignored with a continuation token. Default 0.
        /// </summary>
        public int Skip
        {
            get { return _Skip; }
            set { _Skip = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Token from the previous page. Empty text counts as null.
        /// </summary>
        public string? ContinuationToken
        {
            get { return _ContinuationToken; }
            set { _ContinuationToken = String.IsNullOrEmpty(value) ? null : Require.MaxLength(value, 4096); }
        }

        /// <summary>
        /// Order. Null uses the order of the list.
        /// </summary>
        public EnumerationOrderEnum? Ordering
        {
            get { return _Ordering; }
            set { _Ordering = Require.Defined(value); }
        }

        /// <summary>
        /// Only records created at or after this time.
        /// </summary>
        public DateTime? CreatedAfterUtc
        {
            get { return _CreatedAfterUtc; }
            set { _CreatedAfterUtc = Require.Utc(value); }
        }

        /// <summary>
        /// Only records created before this time.
        /// </summary>
        public DateTime? CreatedBeforeUtc
        {
            get { return _CreatedBeforeUtc; }
            set { _CreatedBeforeUtc = Require.Utc(value); }
        }

        /// <summary>
        /// Text that must appear in the main text fields, ignoring case. At most 256 characters.
        /// </summary>
        public string? Search
        {
            get { return _Search; }
            set { _Search = String.IsNullOrWhiteSpace(value) ? null : Require.MaxLength(value, 256); }
        }

        /// <summary>
        /// Record the listed records belong to, set by the route. Null for lists without a parent.
        /// </summary>
        [JsonIgnore]
        public string? ParentId { get; set; }

        /// <summary>
        /// Add the conditions of a derived filter.
        /// </summary>
        /// <param name="conditions">Conditions to add to.</param>
        protected internal virtual void AddConditions(SqlConditions conditions)
        {
        }
    }
}
