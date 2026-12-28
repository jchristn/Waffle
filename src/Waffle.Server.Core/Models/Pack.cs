namespace Waffle.Server.Core.Models
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// A task pack. The server stores packs and never runs their commands.
    /// </summary>
    public class Pack : IEntity
    {
        private string _Id = Ids.New(Ids.Pack);
        private string _TenantId = "";
        private string _Name = "";
        private string _Hash = "";
        private int _FileCount = 0;
        private long _SizeBytes = 0;
        private int _TaskCount = 0;
        private List<string> _Errors = new List<string>();
        private DateTime _UpdatedUtc = Require.Now();
        private DateTime _CreatedUtc = Require.Now();

        /// <summary>
        /// Record id with the prefix <c>pck_</c>.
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
        /// Display name, unique within the tenant.
        /// </summary>
        public string Name
        {
            get { return _Name; }
            set { _Name = Require.NotBlank(value); }
        }

        /// <summary>
        /// Description.
        /// </summary>
        public string? Description { get; set; }

        /// <summary>
        /// Version from the pack.
        /// </summary>
        public string? Version { get; set; }

        /// <summary>
        /// What its tasks are about: the <c>domain</c> of the pack.
        /// </summary>
        public string? Language { get; set; }

        /// <summary>
        /// Whether it ships with Waffle. Such a pack can be read and copied, not changed or run. Not stored. Default false.
        /// </summary>
        public bool BuiltIn { get; set; } = false;

        /// <summary>
        /// Content hash of the pack: the one that <c>waffle pack validate</c> and the policy of a runner show, without its prefix <c>sha256:</c>. Runners approve packs by it.
        /// </summary>
        public string Hash
        {
            get { return _Hash; }
            set { _Hash = value ?? ""; }
        }

        /// <summary>
        /// Files.
        /// </summary>
        public int FileCount
        {
            get { return _FileCount; }
            set { _FileCount = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Total size.
        /// </summary>
        public long SizeBytes
        {
            get { return _SizeBytes; }
            set { _SizeBytes = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Tasks.
        /// </summary>
        public int TaskCount
        {
            get { return _TaskCount; }
            set { _TaskCount = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Whether validation passed.
        /// </summary>
        public bool Valid { get; set; } = false;

        /// <summary>
        /// Validation errors, at most 100.
        /// </summary>
        public List<string> Errors
        {
            get { return _Errors; }
            set { _Errors = Require.NoNulls(value); }
        }

        /// <summary>
        /// Last change.
        /// </summary>
        public DateTime UpdatedUtc
        {
            get { return _UpdatedUtc; }
            set { _UpdatedUtc = Require.Utc(value); }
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
