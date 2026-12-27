namespace Waffle.Benchmarks
{
    using System;

    /// <summary>
    /// A file of a benchmark at a pinned revision. Not thread safe.
    /// </summary>
    public sealed class BenchmarkFile
    {
        private string _Name = "file";
        private string _Revision = "";
        private string _Sha256 = "";
        private long _Size = 0;
        private string _License = "";

        /// <summary>
        /// File name in the cache.
        /// </summary>
        public string Name
        {
            get { return _Name; }
            set { _Name = Guard.NotBlank(value); }
        }

        /// <summary>
        /// Address at the official source, or null for a file that the user supplies.
        /// </summary>
        public string? Url { get; set; } = null;

        /// <summary>
        /// Commit or version of the source.
        /// </summary>
        public string Revision
        {
            get { return _Revision; }
            set { _Revision = Guard.NotNull(value); }
        }

        /// <summary>
        /// SHA-256 of the content in lower case hexadecimal, or empty for a file that the user supplies.
        /// </summary>
        public string Sha256
        {
            get { return _Sha256; }
            set { _Sha256 = Guard.NotNull(value); }
        }

        /// <summary>
        /// Size in bytes.
        /// </summary>
        public long Size
        {
            get { return _Size; }
            set { _Size = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// License of the file at its source.
        /// </summary>
        public string License
        {
            get { return _License; }
            set { _License = Guard.NotNull(value); }
        }
    }
}
