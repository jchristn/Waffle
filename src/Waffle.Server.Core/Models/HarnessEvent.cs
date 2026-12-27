namespace Waffle.Server.Core.Models
{
    using System;

    /// <summary>
    /// One event reported by a harness.
    /// </summary>
    public class HarnessEvent : IEntity
    {
        private string _Id = Ids.New(Ids.HarnessEvent);
        private string _TenantId = "";
        private string _RunId = "";
        private string _TrialId = "";
        private long _Sequence = 0;
        private string _EventType = "";
        private double? _OffsetMs = null;
        private DateTime _CreatedUtc = Require.Now();

        /// <summary>
        /// Record id with the prefix <c>hev_</c>.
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
        /// Trial.
        /// </summary>
        public string TrialId
        {
            get { return _TrialId; }
            set { _TrialId = Require.NotBlank(value); }
        }

        /// <summary>
        /// Order within the trial.
        /// </summary>
        public long Sequence
        {
            get { return _Sequence; }
            set { _Sequence = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Event type.
        /// </summary>
        public string EventType
        {
            get { return _EventType; }
            set { _EventType = Require.NotBlank(value); }
        }

        /// <summary>
        /// Milliseconds from the start of the agent program.
        /// </summary>
        public double? OffsetMs
        {
            get { return _OffsetMs; }
            set { _OffsetMs = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Event as received.
        /// </summary>
        public string? PayloadId { get; set; }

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
