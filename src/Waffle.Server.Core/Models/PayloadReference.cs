namespace Waffle.Server.Core.Models
{
    using System;

    /// <summary>
    /// A use of a payload.
    /// </summary>
    public class PayloadReference : IEntity
    {
        private string _Id = Ids.New(Ids.PayloadReference);
        private string _TenantId = "";
        private string _PayloadId = "";
        private string _OwnerType = "";
        private string _OwnerId = "";
        private string _Field = "";
        private DateTime _CreatedUtc = Require.Now();

        /// <summary>
        /// Record id with the prefix <c>pre_</c>.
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
        /// Payload.
        /// </summary>
        public string PayloadId
        {
            get { return _PayloadId; }
            set { _PayloadId = Require.NotBlank(value); }
        }

        /// <summary>
        /// Run.
        /// </summary>
        public string? RunId { get; set; }

        /// <summary>
        /// Kind of record that uses it.
        /// </summary>
        public string OwnerType
        {
            get { return _OwnerType; }
            set { _OwnerType = Require.NotBlank(value); }
        }

        /// <summary>
        /// Record that uses it.
        /// </summary>
        public string OwnerId
        {
            get { return _OwnerId; }
            set { _OwnerId = Require.NotBlank(value); }
        }

        /// <summary>
        /// Field that holds it.
        /// </summary>
        public string Field
        {
            get { return _Field; }
            set { _Field = value ?? ""; }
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
