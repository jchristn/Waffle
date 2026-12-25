namespace Waffle.Server.Core.Models
{
    using System;

    /// <summary>
    /// A phase of a run.
    /// </summary>
    public class RunPhase : IEntity
    {
        private string _Id = Ids.New(Ids.RunPhase);
        private string _TenantId = "";
        private string _RunId = "";
        private int _Position = 0;
        private string _Name = "";
        private string _Status = "";
        private DateTime? _StartedUtc = null;
        private double? _StartOffsetMs = null;
        private double? _DurationMs = null;
        private double? _QueuedMs = null;
        private double? _ActiveMs = null;
        private int _ItemCount = 0;
        private int _CompletedCount = 0;
        private DateTime _CreatedUtc = Require.Now();

        /// <summary>
        /// Record id with the prefix <c>rph_</c>.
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
        /// <c>load</c>, <c>plan</c>, <c>generate</c>, <c>evaluate</c>, <c>judge</c>, <c>performance</c>, <c>packs</c> or <c>score</c>.
        /// </summary>
        public string Name
        {
            get { return _Name; }
            set { _Name = Require.NotBlank(value); }
        }

        /// <summary>
        /// <c>running</c>, <c>completed</c>, <c>failed</c>, <c>skipped</c> or <c>cancelled</c>.
        /// </summary>
        public string Status
        {
            get { return _Status; }
            set { _Status = value ?? ""; }
        }

        /// <summary>
        /// Start.
        /// </summary>
        public DateTime? StartedUtc
        {
            get { return _StartedUtc; }
            set { _StartedUtc = Require.Utc(value); }
        }

        /// <summary>
        /// Milliseconds from the start of the run.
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
        /// Time spent waiting.
        /// </summary>
        public double? QueuedMs
        {
            get { return _QueuedMs; }
            set { _QueuedMs = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Time spent working.
        /// </summary>
        public double? ActiveMs
        {
            get { return _ActiveMs; }
            set { _ActiveMs = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Items to do.
        /// </summary>
        public int ItemCount
        {
            get { return _ItemCount; }
            set { _ItemCount = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Items done.
        /// </summary>
        public int CompletedCount
        {
            get { return _CompletedCount; }
            set { _CompletedCount = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Limit that stopped it.
        /// </summary>
        public string? LimitReached { get; set; }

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
