namespace Waffle.Server.Core.Requests
{
    using System;
    using Waffle.Server.Core.Enums;

    /// <summary>
    /// Credential to create or change.
    /// </summary>
    public class CredentialRequest
    {
        private string? _UserId = null;
        private string? _Name = null;
        private RoleEnum? _Role = null;
        private DateTime? _ExpiresUtc = null;

        /// <summary>
        /// Owning user. Default: the caller. Ignored in an update.
        /// </summary>
        public string? UserId
        {
            get { return _UserId; }
            set { _UserId = Require.MaxLength(value, 64); }
        }

        /// <summary>
        /// Display name. Required to create.
        /// </summary>
        public string? Name
        {
            get { return _Name; }
            set { _Name = Require.MaxLength(value, 128); }
        }

        /// <summary>
        /// Role, never above the owner's. Default <c>viewer</c>.
        /// </summary>
        public RoleEnum? Role
        {
            get { return _Role; }
            set { _Role = Require.Defined(value); }
        }

        /// <summary>
        /// Whether it can be used.
        /// </summary>
        public bool? Active { get; set; }

        /// <summary>
        /// When it stops working. Must be in the future.
        /// </summary>
        public DateTime? ExpiresUtc
        {
            get { return _ExpiresUtc; }
            set { _ExpiresUtc = Require.Utc(value); }
        }
    }
}
