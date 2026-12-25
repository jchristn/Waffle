namespace Waffle.Packs
{
    /// <summary>
    /// How one file compares with what was expected.
    /// </summary>
    public class PackFileOutcome
    {
        private string _Path = "";
        private string _Reason = "";
        private string _ExpectedHash = "";

        /// <summary>
        /// File in the workspace. Never null.
        /// </summary>
        public string Path
        {
            get { return _Path; }
            set { _Path = value ?? ""; }
        }

        /// <summary>
        /// True when every byte is the same.
        /// </summary>
        public bool Matched { get; set; }

        /// <summary>
        /// What differs, or empty. Never null.
        /// </summary>
        public string Reason
        {
            get { return _Reason; }
            set { _Reason = value ?? ""; }
        }

        /// <summary>
        /// SHA-256 of the expected bytes, or their hash of the workspace's own kind when only hashes could be compared. Never
        /// null.
        /// </summary>
        public string ExpectedHash
        {
            get { return _ExpectedHash; }
            set { _ExpectedHash = value ?? ""; }
        }

        /// <summary>
        /// The same hash of the actual bytes, or null when the file is missing.
        /// </summary>
        public string? ActualHash { get; set; }
    }
}
