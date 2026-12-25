namespace Waffle.Server.Core.Models
{
    using System;

    /// <summary>
    /// A label of a run, kept as rows so runs can be filtered.
    /// </summary>
    public class RunLabel : IEntity
    {
        private string _Id = Ids.New(Ids.RunLabel);
        private string _TenantId = "";
        private string _RunId = "";
        private string _Name = "";
        private string _Value = "";
        private DateTime _CreatedUtc = Require.Now();

        /// <summary>
        /// Record id with the prefix <c>rlb_</c>.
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
        /// Run.
        /// </summary>
        public string RunId
        {
            get { return _RunId; }
            set { _RunId = Require.NotBlank(value); }
        }

        /// <summary>
        /// Label name.
        /// </summary>
        public string Name
        {
            get { return _Name; }
            set { _Name = Require.NotBlank(value); }
        }

        /// <summary>
        /// Label value.
        /// </summary>
        public string Value
        {
            get { return _Value; }
            set { _Value = value ?? ""; }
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
