namespace Waffle.Server.Core.Models
{
    using System;

    /// <summary>
    /// A security relevant event. Audit events outlive the accounts in them.
    /// </summary>
    public class AuditEvent : IEntity
    {
        /// <summary>
        /// Longest name that is kept.
        /// </summary>
        public const int MaxNameLength = 256;

        private string _Id = Ids.New(Ids.AuditEvent);
        private string _EventType = "";
        private string _Outcome = "";
        private string? _ResourceName = null;
        private int? _StatusCode = null;
        private DateTime _CreatedUtc = Require.Now();

        /// <summary>
        /// Record id with the prefix <c>aud_</c>.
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
        /// Event, for example <c>loginSucceeded</c>, <c>loginFailed</c>, <c>accessDenied</c>, <c>payloadRead</c>, <c>settingsChanged</c>.
        /// </summary>
        public string EventType
        {
            get { return _EventType; }
            set { _EventType = Require.NotBlank(value); }
        }

        /// <summary>
        /// <c>success</c>, <c>failure</c> or <c>denied</c>.
        /// </summary>
        public string Outcome
        {
            get { return _Outcome; }
            set { _Outcome = Require.NotBlank(value); }
        }

        /// <summary>
        /// Acting user.
        /// </summary>
        public string? UserId { get; set; }

        /// <summary>
        /// Acting credential.
        /// </summary>
        public string? CredentialId { get; set; }

        /// <summary>
        /// Email address or access key of the caller.
        /// </summary>
        public string? Principal { get; set; }

        /// <summary>
        /// HTTP method.
        /// </summary>
        public string? Method { get; set; }

        /// <summary>
        /// Route template.
        /// </summary>
        public string? Path { get; set; }

        /// <summary>
        /// Kind of record.
        /// </summary>
        public string? ResourceType { get; set; }

        /// <summary>
        /// Record.
        /// </summary>
        public string? ResourceId { get; set; }

        /// <summary>
        /// Name of the record when the event happened, or null. At most <see cref="MaxNameLength"/> characters, longer names are cut.
        /// </summary>
        public string? ResourceName
        {
            get { return _ResourceName; }
            set { _ResourceName = String.IsNullOrWhiteSpace(value) ? null : value.Length > MaxNameLength ? value.Substring(0, MaxNameLength) : value; }
        }

        /// <summary>
        /// Explanation.
        /// </summary>
        public string? Reason { get; set; }

        /// <summary>
        /// Response status.
        /// </summary>
        public int? StatusCode
        {
            get { return _StatusCode; }
            set { _StatusCode = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Caller address.
        /// </summary>
        public string? SourceIp { get; set; }

        /// <summary>
        /// Request id.
        /// </summary>
        public string? RequestId { get; set; }

        /// <summary>
        /// Trace id.
        /// </summary>
        public string? TraceId { get; set; }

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
