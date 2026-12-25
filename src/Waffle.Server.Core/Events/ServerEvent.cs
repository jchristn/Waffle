namespace Waffle.Server.Core.Events
{
    using System;
    using System.Text.Json;
    using System.Text.Json.Serialization;
    using Waffle.Server.Core.Enums;

    /// <summary>
    /// Something that happened on the server.
    /// </summary>
    public sealed class ServerEvent
    {
        /// <summary>
        /// Event type, such as <c>run.updated</c>.
        /// </summary>
        public string Type { get; }

        /// <summary>
        /// Number that rises within an instance of the server.
        /// </summary>
        public long Sequence { get; }

        /// <summary>
        /// When it happened, in UTC.
        /// </summary>
        public DateTime TimestampUtc { get; } = Require.Now();

        /// <summary>
        /// Tenant, or null.
        /// </summary>
        public string? TenantId { get; }

        /// <summary>
        /// Run, or null.
        /// </summary>
        public string? RunId { get; }

        /// <summary>
        /// Data that depends on the type.
        /// </summary>
        public JsonElement Data { get; }

        /// <summary>
        /// Lowest role that may see it.
        /// </summary>
        [JsonIgnore]
        public RoleEnum RequiredRole { get; }

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="type">Event type.</param>
        /// <param name="sequence">Number, 1 or more.</param>
        /// <param name="tenantId">Tenant, or null.</param>
        /// <param name="runId">Run, or null.</param>
        /// <param name="data">Data.</param>
        /// <param name="requiredRole">Lowest role that may see it.</param>
        public ServerEvent(string type, long sequence, string? tenantId, string? runId, JsonElement data, RoleEnum requiredRole)
        {
            Type = Require.NotBlank(type, nameof(type));
            Sequence = Require.Range(sequence, 1L, Int64.MaxValue, nameof(sequence));
            TenantId = tenantId;
            RunId = runId;
            Data = data;
            RequiredRole = Require.Defined(requiredRole, nameof(requiredRole));
        }
    }
}
