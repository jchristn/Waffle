namespace Waffle.Server.Core.Requests
{
    /// <summary>
    /// Sign-in request.
    /// </summary>
    public class LoginRequest
    {
        private string? _Email = null;
        private string? _Password = null;
        private string? _TenantId = null;

        /// <summary>
        /// Email address. Required.
        /// </summary>
        public string? Email
        {
            get { return _Email; }
            set { _Email = Require.MaxLength(value, 256); }
        }

        /// <summary>
        /// Password. Required.
        /// </summary>
        public string? Password
        {
            get { return _Password; }
            set { _Password = Require.MaxLength(value, 1024); }
        }

        /// <summary>
        /// Tenant. Needed only when the same email address and password exist in several tenants.
        /// </summary>
        public string? TenantId
        {
            get { return _TenantId; }
            set { _TenantId = Require.MaxLength(value, 64); }
        }
    }
}
