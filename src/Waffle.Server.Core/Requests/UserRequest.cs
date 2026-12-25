namespace Waffle.Server.Core.Requests
{
    using Waffle.Server.Core.Enums;

    /// <summary>
    /// User to create or change.
    /// </summary>
    public class UserRequest
    {
        private string? _Email = null;
        private string? _Password = null;
        private string? _FirstName = null;
        private string? _LastName = null;
        private RoleEnum? _Role = null;

        /// <summary>
        /// Email address. Required to create.
        /// </summary>
        public string? Email
        {
            get { return _Email; }
            set { _Email = Require.MaxLength(value, 256); }
        }

        /// <summary>
        /// Password, 8 to 1024 characters. Required to create.
        /// </summary>
        public string? Password
        {
            get { return _Password; }
            set { _Password = Require.MaxLength(value, 1024); }
        }

        /// <summary>
        /// First name.
        /// </summary>
        public string? FirstName
        {
            get { return _FirstName; }
            set { _FirstName = Require.MaxLength(value, 128); }
        }

        /// <summary>
        /// Last name.
        /// </summary>
        public string? LastName
        {
            get { return _LastName; }
            set { _LastName = Require.MaxLength(value, 128); }
        }

        /// <summary>
        /// Role, never above the caller's. Default <c>viewer</c>.
        /// </summary>
        public RoleEnum? Role
        {
            get { return _Role; }
            set { _Role = Require.Defined(value); }
        }

        /// <summary>
        /// Whether the user can sign in.
        /// </summary>
        public bool? Active { get; set; }
    }
}
