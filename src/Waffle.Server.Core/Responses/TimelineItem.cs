namespace Waffle.Server.Core.Responses
{
    /// <summary>
    /// A bar on the timeline of a trial.
    /// </summary>
    public class TimelineItem
    {
        private string _Id = "";
        private string _Kind = "";
        private double? _StartOffsetMs = null;
        private double? _DurationMs = null;
        private int _Position = 0;

        /// <summary>
        /// Record id.
        /// </summary>
        public string Id
        {
            get { return _Id; }
            set { _Id = value ?? ""; }
        }

        /// <summary>
        /// Record it belongs to.
        /// </summary>
        public string? ParentId { get; set; }

        /// <summary>
        /// <c>turn</c>, <c>request</c>, <c>attempt</c>, <c>toolCall</c>, <c>command</c>, <c>check</c> or <c>judgeVote</c>.
        /// </summary>
        public string Kind
        {
            get { return _Kind; }
            set { _Kind = value ?? ""; }
        }

        /// <summary>
        /// Label.
        /// </summary>
        public string? Name { get; set; }

        /// <summary>
        /// Status.
        /// </summary>
        public string? Status { get; set; }

        /// <summary>
        /// Milliseconds from the start of the run. Null when it was not recorded.
        /// </summary>
        public double? StartOffsetMs
        {
            get { return _StartOffsetMs; }
            set { _StartOffsetMs = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Duration.
        /// </summary>
        public double? DurationMs
        {
            get { return _DurationMs; }
            set { _DurationMs = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Order within its kind.
        /// </summary>
        public int Position
        {
            get { return _Position; }
            set { _Position = Require.AtLeastZero(value); }
        }
    }
}
