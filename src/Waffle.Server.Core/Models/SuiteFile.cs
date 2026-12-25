namespace Waffle.Server.Core.Models
{
    using System;

    /// <summary>
    /// One file of a suite.
    /// </summary>
    public class SuiteFile : IEntity
    {
        private string _Id = Ids.New(Ids.SuiteFile);
        private string _SuiteId = "";
        private string _Path = "";
        private string _Hash = "";
        private long _SizeBytes = 0;
        private DateTime _CreatedUtc = Require.Now();

        /// <summary>
        /// Record id with the prefix <c>sfl_</c>.
        /// </summary>
        public string Id
        {
            get { return _Id; }
            set { _Id = Require.NotBlank(value); }
        }

        /// <summary>
        /// Tenant. Null for built-in records.
        /// </summary>
        public string? TenantId { get; set; }

        /// <summary>
        /// Suite.
        /// </summary>
        public string SuiteId
        {
            get { return _SuiteId; }
            set { _SuiteId = Require.NotBlank(value); }
        }

        /// <summary>
        /// Relative path with forward slashes.
        /// </summary>
        public string Path
        {
            get { return _Path; }
            set { _Path = Require.NotBlank(value); }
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
        /// Size.
        /// </summary>
        public long SizeBytes
        {
            get { return _SizeBytes; }
            set { _SizeBytes = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Text content.
        /// </summary>
        public string? Content { get; set; }

        /// <summary>
        /// When the record was created.
        /// </summary>
        public DateTime CreatedUtc
        {
            get { return _CreatedUtc; }
            set { _CreatedUtc = Require.Utc(value); }
        }
    }
}
