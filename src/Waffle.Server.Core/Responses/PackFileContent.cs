namespace Waffle.Server.Core.Responses
{
    /// <summary>
    /// A file of a pack with its content.
    /// </summary>
    public class PackFileContent
    {
        private string _Path = "";
        private long _SizeBytes = 0;

        /// <summary>
        /// Relative path with forward slashes.
        /// </summary>
        public string Path
        {
            get { return _Path; }
            set { _Path = value ?? ""; }
        }

        /// <summary>
        /// Size in bytes.
        /// </summary>
        public long SizeBytes
        {
            get { return _SizeBytes; }
            set { _SizeBytes = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// The content, or null when it is no UTF-8 text or longer than 1,000,000 bytes. A byte order mark is left out.
        /// </summary>
        public string? Text { get; set; }
    }
}
