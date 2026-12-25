namespace Waffle.Server.Core.Models
{
    using System;

    /// <summary>
    /// Something that happened to a runner.
    /// </summary>
    public class RunnerEvent : IEntity
    {
        private string _Id = Ids.New(Ids.RunnerEvent);
        private string _TenantId = "";
        private string _RunnerId = "";
        private string _EventType = "";
        private DateTime _CreatedUtc = Require.Now();

        /// <summary>
        /// Record id with the prefix <c>rne_</c>.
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
        /// Runner.
        /// </summary>
        public string RunnerId
        {
            get { return _RunnerId; }
            set { _RunnerId = Require.NotBlank(value); }
        }

        /// <summary>
        /// Event, for example <c>enrolled</c>, <c>connected</c>, <c>disconnected</c>, <c>revoked</c>.
        /// </summary>
        public string EventType
        {
            get { return _EventType; }
            set { _EventType = Require.NotBlank(value); }
        }

        /// <summary>
        /// Explanation.
        /// </summary>
        public string? Message { get; set; }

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
