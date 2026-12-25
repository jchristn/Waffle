namespace Waffle.Server.Core.Requests
{
    /// <summary>
    /// Password change of the caller.
    /// </summary>
    public class PasswordChangeRequest
    {
        private string? _CurrentPassword = null;
        private string? _NewPassword = null;

        /// <summary>
        /// Current password. Required.
        /// </summary>
        public string? CurrentPassword
        {
            get { return _CurrentPassword; }
            set { _CurrentPassword = Require.MaxLength(value, 1024); }
        }

        /// <summary>
        /// New password, 8 to 1024 characters. Required.
        /// </summary>
        public string? NewPassword
        {
            get { return _NewPassword; }
            set { _NewPassword = Require.MaxLength(value, 1024); }
        }
    }
}
