namespace Waffle.Server.Core.Models
{
    using System;
    using System.Text.Json.Serialization;
    using Waffle.Server.Core.Enums;

    /// <summary>
    /// An access key and secret for automation. The secret is shown once, when it is created.
    /// </summary>
    public class Credential : IEntity
    {
        private string _Id = Ids.New(Ids.Credential);
        private string _TenantId = "";
        private string _UserId = "";
        private string _Name = "";
        private string _AccessKey = "";
        private string _SecretHash = "";
        private string _SecretLast4 = "";
        private RoleEnum _Role = RoleEnum.Viewer;
        private DateTime? _ExpiresUtc = null;
        private DateTime? _LastUsedUtc = null;
        private DateTime _UpdatedUtc = Require.Now();
        private DateTime _CreatedUtc = Require.Now();

        /// <summary>
        /// Record id with the prefix <c>crd_</c>.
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
        /// Owning user.
        /// </summary>
        public string UserId
        {
            get { return _UserId; }
            set { _UserId = Require.NotBlank(value); }
        }

        /// <summary>
        /// Display name.
        /// </summary>
        public string Name
        {
            get { return _Name; }
            set { _Name = Require.NotBlank(value); }
        }

        /// <summary>
        /// Public part of the key.
        /// </summary>
        public string AccessKey
        {
            get { return _AccessKey; }
            set { _AccessKey = Require.NotBlank(value); }
        }

        /// <summary>
        /// SHA-256 of the secret.
        /// </summary>
        [JsonIgnore]
        public string SecretHash
        {
            get { return _SecretHash; }
            set { _SecretHash = value ?? ""; }
        }

        /// <summary>
        /// Last four characters of the secret.
        /// </summary>
        public string SecretLast4
        {
            get { return _SecretLast4; }
            set { _SecretLast4 = value ?? ""; }
        }

        /// <summary>
        /// Role, never above the owner's.
        /// </summary>
        public RoleEnum Role
        {
            get { return _Role; }
            set { _Role = Require.Defined(value); }
        }

        /// <summary>
        /// Whether it can be used. Default true.
        /// </summary>
        public bool Active { get; set; } = true;

        /// <summary>
        /// When it stops working. Null means never.
        /// </summary>
        public DateTime? ExpiresUtc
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
