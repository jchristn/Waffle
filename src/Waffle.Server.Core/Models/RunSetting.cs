namespace Waffle.Server.Core.Models
{
    using System;

    /// <summary>
    /// A resolved setting and where its value came from.
    /// </summary>
    public class RunSetting : IEntity
    {
        private string _Id = Ids.New(Ids.RunSetting);
        private string _TenantId = "";
        private string _RunId = "";
        private int _Position = 0;
        private string _Step = "";
        private string _Name = "";
        private string _Origin = "";
        private DateTime _CreatedUtc = Require.Now();

        /// <summary>
        /// Record id with the prefix <c>rst_</c>.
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
        /// Order.
        /// </summary>
        public int Position
        {
            get { return _Position; }
            set { _Position = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// <c>run</c>, <c>behavior</c>, <c>judging</c>, <c>performance</c> or <c>packs</c>.
        /// </summary>
        public string Step
        {
            get { return _Step; }
            set { _Step = value ?? ""; }
        }

        /// <summary>
        /// Scope the value applies to, such as <c>dimension safety</c>.
        /// </summary>
        public string? Scope { get; set; }

        /// <summary>
        /// Setting name.
        /// </summary>
        public string Name
        {
            get { return _Name; }
            set { _Name = Require.NotBlank(value); }
        }

        /// <summary>
        /// Value as text. Null means not set.
        /// </summary>
        public string? Value { get; set; }

        /// <summary>
        /// Where the value came from, such as <c>default</c>, <c>profile</c> or <c>dimension safety</c>.
        /// </summary>
        public string Origin
        {
            get { return _Origin; }
            set { _Origin = value ?? ""; }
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
