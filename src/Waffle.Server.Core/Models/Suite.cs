namespace Waffle.Server.Core.Models
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// A set of case templates. Built-in suites are visible to every tenant and cannot be changed.
    /// </summary>
    public class Suite : IEntity
    {
        private string _Id = Ids.New(Ids.Suite);
        private string _Name = "";
        private string _Hash = "";
        private int _FileCount = 0;
        private long _SizeBytes = 0;
        private int _SuiteCount = 0;
        private int _TemplateCount = 0;
        private List<string> _Dimensions = new List<string>();
        private List<string> _Errors = new List<string>();
        private DateTime _UpdatedUtc = Require.Now();
        private DateTime _CreatedUtc = Require.Now();

        /// <summary>
        /// Record id with the prefix <c>sui_</c>.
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
        /// Whether it ships with Waffle.
        /// </summary>
        public bool BuiltIn { get; set; } = false;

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
        /// SHA-256 over all files.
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
        /// Suite documents in it.
        /// </summary>
        public int SuiteCount
        {
            get { return _SuiteCount; }
            set { _SuiteCount = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Case templates in it.
        /// </summary>
        public int TemplateCount
        {
            get { return _TemplateCount; }
            set { _TemplateCount = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Dimensions its templates belong to.
        /// </summary>
        public List<string> Dimensions
        {
            get { return _Dimensions; }
            set { _Dimensions = Require.NoNulls(value); }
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
