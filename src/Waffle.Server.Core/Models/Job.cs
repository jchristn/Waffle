namespace Waffle.Server.Core.Models
{
    using System;
    using System.Text.Json.Serialization;
    using Waffle.Server.Core.Enums;

    /// <summary>
    /// Background work.
    /// </summary>
    public class Job : IEntity
    {
        private string _Id = Ids.New(Ids.Job);
        private string _Kind = "";
        private JobStateEnum _State = default;
        private string _Payload = "";
        private long _ProgressDone = 0;
        private long? _ProgressTotal = null;
        private int _Attempts = 0;
        private int _MaxAttempts = 3;
        private DateTime? _LeaseUntilUtc = null;
        private DateTime? _StartedUtc = null;
        private DateTime? _CompletedUtc = null;
        private DateTime _UpdatedUtc = Require.Now();
        private DateTime _CreatedUtc = Require.Now();

        /// <summary>
        /// Record id with the prefix <c>job_</c>.
        /// </summary>
        public string Id
        {
            get { return _Id; }
            set { _Id = Require.NotBlank(value); }
        }

        /// <summary>
        /// Tenant. Null for records of the server itself.
        /// </summary>
        public string? TenantId { get; set; }

        /// <summary>
        /// <c>import</c>, <c>export</c> or <c>retention</c>.
        /// </summary>
        public string Kind
        {
            get { return _Kind; }
            set { _Kind = Require.NotBlank(value); }
        }

        /// <summary>
        /// State.
        /// </summary>
        public JobStateEnum State
        {
            get { return _State; }
            set { _State = Require.Defined(value); }
        }

        /// <summary>
        /// Key that stops the same work from being queued twice.
        /// </summary>
        [JsonIgnore]
        public string? PurposeKey { get; set; }

        /// <summary>
        /// Job input.
        /// </summary>
        [JsonIgnore]
        public string Payload
        {
            get { return _Payload; }
            set { _Payload = value ?? ""; }
        }

        /// <summary>
        /// Where to continue after a restart.
        /// </summary>
        [JsonIgnore]
        public string? Cursor { get; set; }

        /// <summary>
        /// Units done.
        /// </summary>
        public long ProgressDone
        {
            get { return _ProgressDone; }
            set { _ProgressDone = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Units in total.
        /// </summary>
        public long? ProgressTotal
        {
            get { return _ProgressTotal; }
            set { _ProgressTotal = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Attempts so far.
        /// </summary>
        public int Attempts
        {
            get { return _Attempts; }
            set { _Attempts = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Attempts allowed. Minimum 1, maximum 100. Default 3.
        /// </summary>
        public int MaxAttempts
        {
            get { return _MaxAttempts; }
            set { _MaxAttempts = Require.Range(value, 1, 100); }
        }

        /// <summary>
        /// Whether cancellation was asked for.
        /// </summary>
        public bool CancelRequested { get; set; } = false;

        /// <summary>
        /// Worker that holds it.
        /// </summary>
        [JsonIgnore]
        public string? LeaseOwner { get; set; }

        /// <summary>
        /// End of the lease.
        /// </summary>
        [JsonIgnore]
        public DateTime? LeaseUntilUtc
        {
            get { return _LeaseUntilUtc; }
            set { _LeaseUntilUtc = Require.Utc(value); }
        }

        /// <summary>
        /// Run it produced or works on.
        /// </summary>
        public string? RunId { get; set; }

        /// <summary>
        /// File it produced.
        /// </summary>
        [JsonIgnore]
        public string? PayloadId { get; set; }

        /// <summary>
        /// Download name of the file it produced.
        /// </summary>
        public string? FileName { get; set; }

        /// <summary>
        /// Stable code when it failed.
        /// </summary>
        public string? ErrorCode { get; set; }

        /// <summary>
        /// Message when it failed.
        /// </summary>
        public string? ErrorMessage { get; set; }

        /// <summary>
        /// User that asked for it.
        /// </summary>
        public string? CreatedByUserId { get; set; }

        /// <summary>
        /// Start.
        /// </summary>
        public DateTime? StartedUtc
        {
            get { return _StartedUtc; }
            set { _StartedUtc = Require.Utc(value); }
        }

        /// <summary>
        /// End.
        /// </summary>
        public DateTime? CompletedUtc
        {
            get { return _CompletedUtc; }
            set { _CompletedUtc = Require.Utc(value); }
        }

        /// <summary>
        /// Last change.
        /// </summary>
        public DateTime UpdatedUtc
        {
            get { return _UpdatedUtc; }
            set { _UpdatedUtc = Require.Utc(value); }
        }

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
