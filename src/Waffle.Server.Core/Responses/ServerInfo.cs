namespace Waffle.Server.Core.Responses
{
    using System;

    /// <summary>
    /// About the server.
    /// </summary>
    public class ServerInfo
    {
        private string _Product = "";
        private string _Version = "";
        private string _Runtime = "";
        private string _OperatingSystem = "";
        private string _InstanceId = "";
        private DateTime _StartedUtc = Require.Now();
        private string _DatabaseType = "";
        private int _SchemaVersion = 0;
        private int _ActiveRuns = 0;
        private int _QueuedRuns = 0;
        private long _ContentBytes = 0;
        private long _ContentLimitBytes = 0;
        private int _MaxPageSize = 0;

        /// <summary>
        /// <c>Waffle</c>.
        /// </summary>
        public string Product
        {
            get { return _Product; }
            set { _Product = value ?? ""; }
        }

        /// <summary>
        /// Version.
        /// </summary>
        public string Version
        {
            get { return _Version; }
            set { _Version = value ?? ""; }
        }

        /// <summary>
        /// Commit.
        /// </summary>
        public string? Commit { get; set; }

        /// <summary>
        /// Runtime.
        /// </summary>
        public string Runtime
        {
            get { return _Runtime; }
            set { _Runtime = value ?? ""; }
        }

        /// <summary>
        /// Operating system.
        /// </summary>
        public string OperatingSystem
        {
            get { return _OperatingSystem; }
            set { _OperatingSystem = value ?? ""; }
        }

        /// <summary>
        /// Changes at every start. Event sequence numbers belong to one instance.
        /// </summary>
        public string InstanceId
        {
            get { return _InstanceId; }
            set { _InstanceId = value ?? ""; }
        }

        /// <summary>
        /// Start.
        /// </summary>
        public DateTime StartedUtc
        {
            get { return _StartedUtc; }
            set { _StartedUtc = Require.Utc(value); }
        }

        /// <summary>
        /// <c>sqlite</c> or <c>postgresql</c>.
        /// </summary>
        public string DatabaseType
        {
            get { return _DatabaseType; }
            set { _DatabaseType = value ?? ""; }
        }

        /// <summary>
        /// Database schema version.
        /// </summary>
        public int SchemaVersion
        {
            get { return _SchemaVersion; }
            set { _SchemaVersion = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Whether the built-in development keys are in use.
        /// </summary>
        public bool DevelopmentKeys { get; set; } = false;

        /// <summary>
        /// Whether the server runs in a container. There, <c>127.0.0.1</c> is the container and not the computer it runs on.
        /// </summary>
        public bool InContainer { get; set; } = false;

        /// <summary>
        /// Whether the server itself can run evaluations.
        /// </summary>
        public bool ServerExecutorAvailable { get; set; } = false;

        /// <summary>
        /// Runs in progress that the caller may see.
        /// </summary>
        public int ActiveRuns
        {
            get { return _ActiveRuns; }
            set { _ActiveRuns = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Runs waiting that the caller may see.
        /// </summary>
        public int QueuedRuns
        {
            get { return _QueuedRuns; }
            set { _QueuedRuns = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Stored content. Zero unless the caller is a system administrator.
        /// </summary>
        public long ContentBytes
        {
            get { return _ContentBytes; }
            set { _ContentBytes = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Content storage limit.
        /// </summary>
        public long ContentLimitBytes
        {
            get { return _ContentLimitBytes; }
            set { _ContentLimitBytes = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Whether content storage passed its warning level.
        /// </summary>
        public bool ContentWarning { get; set; } = false;

        /// <summary>
        /// Largest page.
        /// </summary>
        public int MaxPageSize
        {
            get { return _MaxPageSize; }
            set { _MaxPageSize = Require.AtLeastZero(value); }
        }
    }
}
