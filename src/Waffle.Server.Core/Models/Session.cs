namespace Waffle.Server.Core.Models
{
    using System;
    using System.Text.Json.Serialization;

    /// <summary>
    /// A sign-in session.
    /// </summary>
    public class Session : IEntity
    {
        private string _Id = Ids.New(Ids.Session);
        private string _TenantId = "";
        private string _UserId = "";
        private string _TokenHash = "";
        private DateTime _ExpiresUtc = Require.Now();
        private DateTime? _LastUsedUtc = null;
        private DateTime? _RevokedUtc = null;
        private DateTime _CreatedUtc = Require.Now();

        /// <summary>
        /// Record id with the prefix <c>ses_</c>.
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
        /// User.
        /// </summary>
        public string UserId
        {
            get { return _UserId; }
            set { _UserId = Require.NotBlank(value); }
        }

        /// <summary>
        /// SHA-256 of the session token.
        /// </summary>
        [JsonIgnore]
        public string TokenHash
        {
            get { return _TokenHash; }
            set { _TokenHash = value ?? ""; }
        }

        /// <summary>
        /// Address that signed in.
        /// </summary>
        public string? SourceIp { get; set; }

        /// <summary>
        /// Client that signed in.
        /// </summary>
        public string? UserAgent { get; set; }

        /// <summary>
        /// Expiry.
        /// </summary>
        public DateTime ExpiresUtc
        {
            get { return _ExpiresUtc; }
            set { _ExpiresUtc = Require.Utc(value); }
        }

        /// <summary>
        /// Last use, recorded at most once a minute.
        /// </summary>
        public DateTime? LastUsedUtc
        {
            get { return _LastUsedUtc; }
            set { _LastUsedUtc = Require.Utc(value); }
        }

        /// <summary>
        /// When it was revoked.
        /// </summary>
        public DateTime? RevokedUtc
        {
            get { return _RevokedUtc; }
            set { _RevokedUtc = Require.Utc(value); }
        }

        /// <summary>
        /// Why it was revoked.
        /// </summary>
        public string? RevocationReason { get; set; }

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
