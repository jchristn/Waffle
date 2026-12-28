namespace Waffle.Server.Core.Responses
{
    /// <summary>
    /// A file of a pack, described for people.
    /// </summary>
    public class PackFileInfo
    {
        private string _Id = "";
        private string _Path = "";
        private long _SizeBytes = 0;
        private string _Hash = "";
        private string _LineEnding = "";

        /// <summary>
        /// Record id of the file.
        /// </summary>
        public string Id
        {
            get { return _Id; }
            set { _Id = value ?? ""; }
        }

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
        /// SHA-256 of the content.
        /// </summary>
        public string Hash
        {
            get { return _Hash; }
            set { _Hash = value ?? ""; }
        }

        /// <summary>
        /// Whether it is UTF-8 text. Other files are shown by name only.
        /// </summary>
        public bool Text { get; set; } = false;

        /// <summary>
        /// Whether the text starts with a byte order mark.
        /// </summary>
        public bool ByteOrderMark { get; set; } = false;

        /// <summary>
        /// A code of <c>packLineEnding</c>.
        /// </summary>
        public string LineEnding
        {
            get { return _LineEnding; }
            set { _LineEnding = value ?? ""; }
        }
    }
}
