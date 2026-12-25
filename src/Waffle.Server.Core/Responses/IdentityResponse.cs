namespace Waffle.Server.Core.Responses
{
    using System;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Models;

    /// <summary>
    /// The caller.
    /// </summary>
    public class IdentityResponse
    {
        private User _User = new User();
        private Tenant _Tenant = new Tenant();
        private RoleEnum _Role = RoleEnum.Viewer;
        private DateTime? _ExpiresUtc = null;

        /// <summary>
        /// User.
        /// </summary>
        public User User
        {
            get { return _User; }
            set { _User = Require.NotNull(value); }
        }

        /// <summary>
        /// Tenant.
        /// </summary>
        public Tenant Tenant
        {
            get { return _Tenant; }
            set { _Tenant = Require.NotNull(value); }
        }

        /// <summary>
        /// Effective role. A credential may have a lower role than its owner.
        /// </summary>
        public RoleEnum Role
        {
            get { return _Role; }
            set { _Role = Require.Defined(value); }
        }

        /// <summary>
        /// Credential used, or null for a session.
        /// </summary>
        public string? CredentialId { get; set; }

        /// <summary>
        /// Session used, or null for a credential.
        /// </summary>
        public string? SessionId { get; set; }

        /// <summary>
        /// When the session or credential expires.
        /// </summary>
        public DateTime? ExpiresUtc
        {
            get { return _ExpiresUtc; }
            set { _ExpiresUtc = Require.Utc(value); }
        }

        /// <summary>
        /// Whether the caller may read captured content.
        /// </summary>
        public bool CanReadContent { get; set; } = false;
    }
}
