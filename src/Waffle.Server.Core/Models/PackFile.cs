namespace Waffle.Server.Core.Models
{
    using System;

    /// <summary>
    /// One file of a pack.
    /// </summary>
    public class PackFile : IEntity
    {
        private string _Id = Ids.New(Ids.PackFile);
        private string _TenantId = "";
        private string _PackId = "";
        private string _Path = "";
        private string _Hash = "";
        private long _SizeBytes = 0;
        private DateTime _CreatedUtc = Require.Now();

        /// <summary>
        /// Record id with the prefix <c>pfl_</c>.
        /// </summary>
        public string Id
        {
            get { return _Id; }
            set { _Id = Require.NotBlank(value); }
        }

        /// <summary>
        /// Tenant. Empty for packs that ship with Waffle.
        /// </summary>
        public string TenantId
        {
            get { return _TenantId; }
            set { _TenantId = Require.NotNull(value); }
        }

        /// <summary>
        /// Pack.
        /// </summary>
        public string PackId
        {
            get { return _PackId; }
            set { _PackId = Require.NotBlank(value); }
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
        /// Payload that holds the content.
        /// </summary>
        public string? PayloadId { get; set; }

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
