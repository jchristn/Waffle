namespace Waffle.Server.Core.Models
{
    using System;
    using System.Collections.Generic;
    using System.Text.Json.Serialization;
    using Waffle.Server.Core.Enums;

    /// <summary>
    /// A computer that runs work for the server.
    /// </summary>
    public class Runner : IEntity
    {
        private string _Id = Ids.New(Ids.Runner);
        private string _TenantId = "";
        private string _Name = "";
        private List<string> _Labels = new List<string>();
        private RunnerStateEnum _State = default;
        private List<string> _Capabilities = new List<string>();
        private int _MaxRuns = 1;
        private int _ActiveRuns = 0;
        private string _CredentialHash = "";
        private DateTime? _ConnectedUtc = null;
        private DateTime? _LastSeenUtc = null;
        private DateTime? _RevokedUtc = null;
        private DateTime _UpdatedUtc = Require.Now();
        private DateTime _CreatedUtc = Require.Now();

        /// <summary>
        /// Record id with the prefix <c>rnr_</c>.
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
        /// Labels used to choose a runner.
        /// </summary>
        public List<string> Labels
        {
            get { return _Labels; }
            set { _Labels = Require.NoNulls(value); }
        }

        /// <summary>
        /// Link state.
        /// </summary>
        public RunnerStateEnum State
        {
            get { return _State; }
            set { _State = Require.Defined(value); }
        }

        /// <summary>
        /// Waffle version.
        /// </summary>
        public string? Version { get; set; }

        /// <summary>
        /// Operating system and architecture.
        /// </summary>
        public string? Platform { get; set; }

        /// <summary>
        /// What its local policy allows, for example <c>api</c>, <c>harness:claude-code</c>.
        /// </summary>
        public List<string> Capabilities
        {
            get { return _Capabilities; }
            set { _Capabilities = Require.NoNulls(value); }
        }

        /// <summary>
        /// Runs it accepts at the same time. Minimum 1, maximum 64. Default 1.
        /// </summary>
        public int MaxRuns
        {
            get { return _MaxRuns; }
            set { _MaxRuns = Require.Range(value, 1, 64); }
        }

        /// <summary>
        /// Runs in progress.
        /// </summary>
        public int ActiveRuns
        {
            get { return _ActiveRuns; }
            set { _ActiveRuns = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// SHA-256 of its credential.
        /// </summary>
        [JsonIgnore]
        public string CredentialHash
        {
            get { return _CredentialHash; }
            set { _CredentialHash = value ?? ""; }
        }

        /// <summary>
        /// Start of the current link.
        /// </summary>
        public DateTime? ConnectedUtc
        {
            get { return _ConnectedUtc; }
            set { _ConnectedUtc = Require.Utc(value); }
        }

        /// <summary>
        /// Last heartbeat.
        /// </summary>
        public DateTime? LastSeenUtc
        {
            get { return _LastSeenUtc; }
            set { _LastSeenUtc = Require.Utc(value); }
        }

        /// <summary>
        /// When it was revoked.
        /// </summary>
        public DateTime? RevokedUtc
        {
            get { return _RevokedUtc; }
            set { _RevokedUtc = Require.Utc(value); }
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
