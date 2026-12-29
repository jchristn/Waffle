namespace Waffle.Server.Core.Models
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// Suite files as a run got them when it was created. A set never changes. Runs with the same files share one.
    /// </summary>
    public class TestSet : IEntity
    {
        private string _Id = Ids.New(Ids.TestSet);
        private string _TenantId = "";
        private string _Hash = "";
        private string _Name = "";
        private Dictionary<string, string> _Files = new Dictionary<string, string>();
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
        /// Hash of the name and the files.
        /// </summary>
        public string Hash
        {
            get { return _Hash; }
            set { _Hash = Require.NotBlank(value); }
        }

        /// <summary>
        /// Name of the source, as reports show it.
        /// </summary>
        public string Name
        {
            get { return _Name; }
            set { _Name = Require.NotBlank(value); }
        }

        /// <summary>
        /// Files, path to content.
        /// </summary>
        public Dictionary<string, string> Files
        {
            get { return _Files; }
            set { _Files = Require.NoNulls(value); }
        }

        /// <summary>
        /// When it was stored.
        /// </summary>
        public DateTime CreatedUtc
        {
            get { return _CreatedUtc; }
            set { _CreatedUtc = Require.Utc(value); }
        }
    }
}
