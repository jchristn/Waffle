namespace Waffle.Server.Core.Models
{
    using System;
    using System.Text.Json.Serialization;
    using Waffle.Server.Core.Enums;

    /// <summary>
    /// A person who signs in with an email address and password.
    /// </summary>
    public class User : IEntity
    {
        private string _Id = Ids.New(Ids.User);
        private string _TenantId = "";
        private string _Email = "";
        private RoleEnum _Role = RoleEnum.Viewer;
        private string _PasswordHash = "";
        private DateTime? _LastLoginUtc = null;
        private DateTime _UpdatedUtc = Require.Now();
        private DateTime _CreatedUtc = Require.Now();

        /// <summary>
        /// Record id with the prefix <c>usr_</c>.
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
        /// Email address, stored in lower case. Unique within the tenant.
        /// </summary>
        public string Email
        {
            get { return _Email; }
            set { _Email = Require.NotBlank(value); }
        }

        /// <summary>
        /// First name.
        /// </summary>
        public string? FirstName { get; set; }

        /// <summary>
        /// Last name.
        /// </summary>
        public string? LastName { get; set; }

        /// <summary>
        /// Role.
        /// </summary>
        public RoleEnum Role
        {
            get { return _Role; }
            set { _Role = Require.Defined(value); }
        }

        /// <summary>
        /// Whether the user can sign in. Default true.
        /// </summary>
        public bool Active { get; set; } = true;

        /// <summary>
        /// Whether the user is protected from deletion.
        /// </summary>
        public bool Protected { get; set; } = false;

        /// <summary>
        /// Salted PBKDF2 hash.
        /// </summary>
        [JsonIgnore]
        public string PasswordHash
        {
            get { return _PasswordHash; }
            set { _PasswordHash = value ?? ""; }
        }

        /// <summary>
        /// Last successful sign-in.
        /// </summary>
        public DateTime? LastLoginUtc
        {
            get { return _LastLoginUtc; }
            set { _LastLoginUtc = Require.Utc(value); }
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
