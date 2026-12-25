namespace Waffle.Server.Core.Models
{
    using System;

    /// <summary>
    /// Captured content, stored compressed on disk under its hash.
    /// </summary>
    public class Payload : IEntity
    {
        private string _Id = Ids.New(Ids.Payload);
        private string _TenantId = "";
        private string _Hash = "";
        private long _SizeBytes = 0;
        private long _StoredBytes = 0;
        private string _ContentType = "";
        private string _Sensitivity = "";
        private DateTime? _ExpiredUtc = null;
        private DateTime _CreatedUtc = Require.Now();

        /// <summary>
        /// Record id with the prefix <c>pay_</c>.
        /// </summary>
        public string Id
        {
            get { return _Id; }
            set { _Id = Require.NotBlank(value); }
        }

        /// <summary>
        /// Tenant.
        /// </summary>
        public string TenantId
        {
            get { return _TenantId; }
            set { _TenantId = Require.NotBlank(value); }
        }

        /// <summary>
        /// SHA-256 of the content.
        /// </summary>
        public string Hash
        {
            get { return _Hash; }
            set { _Hash = Require.NotBlank(value); }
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
        /// Size on disk.
        /// </summary>
        public long StoredBytes
        {
            get { return _StoredBytes; }
            set { _StoredBytes = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Media type.
        /// </summary>
        public string ContentType
        {
            get { return _ContentType; }
            set { _ContentType = value ?? ""; }
        }

        /// <summary>
        /// <c>content</c>, <c>report</c> or <c>export</c>.
        /// </summary>
        public string Sensitivity
        {
            get { return _Sensitivity; }
            set { _Sensitivity = value ?? ""; }
        }

        /// <summary>
        /// When retention deleted the content. The hash and size remain.
        /// </summary>
        public DateTime? ExpiredUtc
        {
            get { return _ExpiredUtc; }
            set { _ExpiredUtc = Require.Utc(value); }
        }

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
