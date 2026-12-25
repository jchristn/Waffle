namespace Waffle.Server.Core.Models
{
    using System;
    using System.Collections.Generic;
    using System.Text.Json.Serialization;

    /// <summary>
    /// A one-time token that enrolls a runner.
    /// </summary>
    public class RunnerEnrollment : IEntity
    {
        private string _Id = Ids.New(Ids.RunnerEnrollment);
        private string _TenantId = "";
        private string _Name = "";
        private List<string> _Labels = new List<string>();
        private string _TokenHash = "";
        private DateTime _ExpiresUtc = Require.Now();
        private DateTime? _UsedUtc = null;
        private DateTime _CreatedUtc = Require.Now();

        /// <summary>
        /// Record id with the prefix <c>ren_</c>.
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
        /// Name the runner will get.
        /// </summary>
        public string Name
        {
            get { return _Name; }
            set { _Name = Require.NotBlank(value); }
        }

        /// <summary>
        /// Labels the runner will get.
        /// </summary>
        public List<string> Labels
        {
            get { return _Labels; }
            set { _Labels = Require.NoNulls(value); }
        }

        /// <summary>
        /// SHA-256 of the token.
        /// </summary>
        [JsonIgnore]
        public string TokenHash
        {
            get { return _TokenHash; }
            set { _TokenHash = value ?? ""; }
        }

        /// <summary>
        /// Expiry.
        /// </summary>
        public DateTime ExpiresUtc
        {
            get { return _ExpiresUtc; }
            set { _ExpiresUtc = Require.Utc(value); }
        }

        /// <summary>
        /// When it was used.
        /// </summary>
        public DateTime? UsedUtc
        {
            get { return _UsedUtc; }
            set { _UsedUtc = Require.Utc(value); }
        }

        /// <summary>
        /// Runner that used it.
        /// </summary>
        public string? RunnerId { get; set; }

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
