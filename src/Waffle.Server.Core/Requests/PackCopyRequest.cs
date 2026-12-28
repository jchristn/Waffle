namespace Waffle.Server.Core.Requests
{
    /// <summary>
    /// Copy of a pack.
    /// </summary>
    public class PackCopyRequest
    {
        private string? _Name = null;

        /// <summary>
        /// Name of the copy. Default: the name of the pack.
        /// </summary>
        public string? Name
        {
            get { return _Name; }
            set { _Name = Require.MaxLength(value, 128); }
        }
    }
}
