namespace Waffle.Reporting
{
    /// <summary>
    /// A suite used by a run.
    /// </summary>
    public class SuiteInfo
    {
        private string _Id = "";
        private int _Version = 0;
        private string _Sha256 = "";
        private string _Source = "embedded";

        /// <summary>
        /// Suite id.
        /// </summary>
        public string Id
        {
            get { return _Id; }
            set { _Id = value ?? ""; }
        }

        /// <summary>
        /// Suite version.
        /// </summary>
        public int Version
        {
            get { return _Version; }
            set { _Version = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// SHA-256 of the normalized suite file.
        /// </summary>
        public string Sha256
        {
            get { return _Sha256; }
            set { _Sha256 = value ?? ""; }
        }

        /// <summary>
        /// embedded or the folder it came from.
        /// </summary>
        public string Source
        {
            get { return _Source; }
            set { _Source = value ?? "embedded"; }
        }
    }
}
