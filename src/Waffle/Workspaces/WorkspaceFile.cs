namespace Waffle.Workspaces
{
    /// <summary>
    /// One file in a snapshot.
    /// </summary>
    public class WorkspaceFile
    {
        private string _Path = "";
        private long _Length = 0;
        private string _Hash = "";

        /// <summary>
        /// Path inside the workspace, with forward slashes. Never null.
        /// </summary>
        public string Path
        {
            get { return _Path; }
            set { _Path = Guard.NotNull(value); }
        }

        /// <summary>
        /// Size in bytes. Negative values become 0.
        /// </summary>
        public long Length
        {
            get { return _Length; }
            set { _Length = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// SHA-256 of the content in lowercase hexadecimal, or of the target for a link. Never null.
        /// </summary>
        public string Hash
        {
            get { return _Hash; }
            set { _Hash = Guard.NotNull(value); }
        }

        /// <summary>
        /// Where a link points, or null for an ordinary file. Links are recorded, never followed.
        /// </summary>
        public string? LinkTarget { get; set; }

        /// <summary>
        /// The bytes, or null for a link and for a file over the snapshot's content limits.
        /// </summary>
        public byte[]? Content { get; set; }
    }
}
