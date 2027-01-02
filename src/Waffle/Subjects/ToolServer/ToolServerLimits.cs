namespace Waffle.Subjects.ToolServer
{
    /// <summary>
    /// What a tool server takes from a harness before it refuses. The defaults are far above what a case needs.
    /// </summary>
    internal sealed class ToolServerLimits
    {
        private int _MaxBodyBytes = 8 * 1024 * 1024;
        private int _MaxCallsPerTurn = 1000;
        private int _MaxConnections = 64;
        private int _RequestTimeoutSeconds = 30;
        private int _IdleTimeoutSeconds = 300;

        /// <summary>
        /// Largest request in bytes. Default 8 MiB. Minimum 1024, maximum 64 MiB.
        /// </summary>
        internal int MaxBodyBytes
        {
            get { return _MaxBodyBytes; }
            set { _MaxBodyBytes = Guard.Setting(value, 1024, 64 * 1024 * 1024); }
        }

        /// <summary>
        /// Calls that one user turn may make. Default 1000. Minimum 1, maximum 100000.
        /// </summary>
        internal int MaxCallsPerTurn
        {
            get { return _MaxCallsPerTurn; }
            set { _MaxCallsPerTurn = Guard.Setting(value, 1, 100000); }
        }

        /// <summary>
        /// Connections open at the same time. Default 64. Minimum 1, maximum 1024.
        /// </summary>
        internal int MaxConnections
        {
            get { return _MaxConnections; }
            set { _MaxConnections = Guard.Setting(value, 1, 1024); }
        }

        /// <summary>
        /// Time for a request to arrive completely, and for its answer to be taken. Default 30 seconds. Minimum 1, maximum 600.
        /// </summary>
        internal int RequestTimeoutSeconds
        {
            get { return _RequestTimeoutSeconds; }
            set { _RequestTimeoutSeconds = Guard.Setting(value, 1, 600); }
        }

        /// <summary>
        /// Time that a connection may stay open without a request. Default 300 seconds. Minimum 1, maximum 86400.
        /// </summary>
        internal int IdleTimeoutSeconds
        {
            get { return _IdleTimeoutSeconds; }
            set { _IdleTimeoutSeconds = Guard.Setting(value, 1, 86400); }
        }
    }
}
