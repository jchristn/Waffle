namespace Waffle.Server.Core.Responses
{
    using System;
    using Waffle.Server.Core.Models;

    /// <summary>
    /// A new session.
    /// </summary>
    public class LoginResponse
    {
        private string _Token = "";
        private DateTime _ExpiresUtc = Require.Now();
        private User _User = new User();
        private Tenant _Tenant = new Tenant();

        /// <summary>
        /// Session token. Send it as <c>Authorization: Bearer &lt;token&gt;</c>.
        /// </summary>
        public string Token
        {
            get { return _Token; }
            set { _Token = value ?? ""; }
        }

        /// <summary>
        /// Expiry.
        /// </summary>
        public DateTime ExpiresUtc
        {
            get { return _ExpiresUtc; }
            set { _ExpiresUtc = Require.Utc(value); }
        }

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
    }
}
