namespace Waffle.Server.Core.Catalog
{
    using System.Collections.Generic;

    /// <summary>
    /// What a check of uploaded files found.
    /// </summary>
    public sealed class SuiteInspection
    {
        private int _SuiteCount = 0;
        private int _ItemCount = 0;
        private List<string> _Errors = new List<string>();
        private List<string> _Warnings = new List<string>();
        private List<string> _Dimensions = new List<string>();

        /// <summary>
        /// Suite documents. Minimum 0. Default 0.
        /// </summary>
        public int SuiteCount
        {
            get { return _SuiteCount; }
            set { _SuiteCount = (int)Require.AtLeastZero((long)value); }
        }

        /// <summary>
        /// Templates or tasks. Minimum 0. Default 0.
        /// </summary>
        public int ItemCount
        {
            get { return _ItemCount; }
            set { _ItemCount = (int)Require.AtLeastZero((long)value); }
        }

        /// <summary>
        /// Errors. Default empty.
        /// </summary>
        public List<string> Errors
        {
            get { return _Errors; }
            set { _Errors = value ?? new List<string>(); }
        }

        /// <summary>
        /// Warnings. Default empty.
        /// </summary>
        public List<string> Warnings
        {
            get { return _Warnings; }
            set { _Warnings = value ?? new List<string>(); }
        }

        /// <summary>
        /// Dimensions of the templates. Default empty.
        /// </summary>
        public List<string> Dimensions
        {
            get { return _Dimensions; }
            set { _Dimensions = value ?? new List<string>(); }
        }

        /// <summary>
        /// Name in the files, or null.
        /// </summary>
        public string? Name { get; set; }

        /// <summary>
        /// Version in the files, or null.
        /// </summary>
        public string? Version { get; set; }

        /// <summary>
        /// Language or toolchain in the files, or null.
        /// </summary>
        public string? Language { get; set; }

        /// <summary>
        /// Content hash by which runners know a pack, or null when it cannot be loaded. Any value is valid.
        /// </summary>
        public string? Hash { get; set; }
    }
}
