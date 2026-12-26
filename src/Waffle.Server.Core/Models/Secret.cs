namespace Waffle.Server.Core.Models
{
    using System;
    using System.Text.Json.Serialization;
    using Waffle.Server.Core.Enums;

    /// <summary>
    /// An encrypted value, usually an endpoint key. The value is never returned.
    /// </summary>
    public class Secret : IEntity
    {
        private string _Id = Ids.New(Ids.Secret);
        private string _TenantId = "";
        private string _Name = "";
        private string _ValueEncrypted = "";
        private SecretKeyStateEnum _KeyState = SecretKeyStateEnum.Current;
        private DateTime _UpdatedUtc = Require.Now();
        private DateTime _CreatedUtc = Require.Now();

        /// <summary>
        /// Record id with the prefix <c>sec_</c>.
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
        /// Last four characters of the value, when it is at least 12 characters long.
        /// </summary>
        public string? Last4 { get; set; }

        /// <summary>
        /// AES-GCM envelope.
        /// </summary>
        [JsonIgnore]
        public string ValueEncrypted
        {
            get { return _ValueEncrypted; }
            set { _ValueEncrypted = value ?? ""; }
        }

        /// <summary>
        /// Master key that encrypted the value.
        /// </summary>
        [JsonIgnore]
        public string? KeyId { get; set; }

        /// <summary>
        /// Which master key encrypted the value. The server works it out for each answer and does not store it. Default current.
        /// </summary>
        public SecretKeyStateEnum KeyState
        {
            get { return _KeyState; }
            set { _KeyState = Require.Defined(value); }
        }

        /// <summary>
        /// Whether the value of this request had white space or line ends around it, which the server left out. Only in the answer to the request that sent
        /// the value. Default false.
        /// </summary>
        public bool ValueTrimmed { get; set; } = false;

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
