namespace Waffle.Server.Core.Requests
{
    /// <summary>
    /// Secret to create or change.
    /// </summary>
    public class SecretRequest
    {
        private string? _Name = null;
        private string? _Description = null;
        private string? _Value = null;

        /// <summary>
        /// Display name. Required to create.
        /// </summary>
        public string? Name
        {
            get { return _Name; }
            set { _Name = Require.MaxLength(value, 128); }
        }

        /// <summary>
        /// Description.
        /// </summary>
        public string? Description
        {
            get { return _Description; }
            set { _Description = Require.MaxLength(value, 1024); }
        }

        /// <summary>
        /// Value. Required to create. Omit it in an update to keep the stored value.
        /// </summary>
        public string? Value
        {
            get { return _Value; }
            set { _Value = Require.MaxLength(value, 65536); }
        }
    }
}
