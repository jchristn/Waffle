namespace Waffle.Server.Core.Models
{
    using System;

    /// <summary>
    /// A test that ships with Waffle as a tenant changed it.
    /// </summary>
    public class StoredTestChange : IEntity
    {
        private string _Id = Ids.New(Ids.TestChange);
        private string _TenantId = "";
        private string _TestId = "";
        private string _Suite = "";
        private int _BaseVersion = 0;
        private string _Hash = "";
        private long _SizeChars = 0;
        private DateTime _UpdatedUtc = Require.Now();
        private DateTime _CreatedUtc = Require.Now();

        /// <summary>
        /// Record id.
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
            set { _TenantId = value ?? ""; }
        }

        /// <summary>
        /// Test id.
        /// </summary>
        public string TestId
        {
            get { return _TestId; }
            set { _TestId = Require.NotBlank(value); }
        }

        /// <summary>
        /// Suite id, as reports show it.
        /// </summary>
        public string Suite
        {
            get { return _Suite; }
            set { _Suite = Require.NotBlank(value); }
        }

        /// <summary>
        /// Version of the suite that the change was made from. Below 0 counts as 0.
        /// </summary>
        public int BaseVersion
        {
            get { return _BaseVersion; }
            set { _BaseVersion = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Hash of the template.
        /// </summary>
        public string Hash
        {
            get { return _Hash; }
            set { _Hash = Require.NotBlank(value); }
        }

        /// <summary>
        /// Length of the template. Below 0 counts as 0.
        /// </summary>
        public long SizeChars
        {
            get { return _SizeChars; }
            set { _SizeChars = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// The whole changed template, JSON. Lists leave it out.
        /// </summary>
        public string? Template { get; set; }

        /// <summary>
        /// User that changed it last.
        /// </summary>
        public string? ChangedByUserId { get; set; }

        /// <summary>
        /// Name of that user at the time.
        /// </summary>
        public string? ChangedByName { get; set; }

        /// <summary>
        /// When it was changed last.
        /// </summary>
        public DateTime UpdatedUtc
        {
            get { return _UpdatedUtc; }
            set { _UpdatedUtc = Require.Utc(value); }
        }

        /// <summary>
        /// When it was changed first.
        /// </summary>
        public DateTime CreatedUtc
        {
            get { return _CreatedUtc; }
            set { _CreatedUtc = Require.Utc(value); }
        }
    }
}
