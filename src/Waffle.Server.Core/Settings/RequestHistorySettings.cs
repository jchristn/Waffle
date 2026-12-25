namespace Waffle.Server.Core.Settings
{
    /// <summary>
    /// Settings: request history.
    /// </summary>
    public class RequestHistorySettings
    {
        private int _MaxBodyBytes = 65536;

        /// <summary>
        /// Whether requests to this server are recorded. Default true.
        /// </summary>
        public bool Enabled { get; set; } = true;

        /// <summary>
        /// Largest part of a body to record in bytes. 0 records no bodies. Minimum 0, maximum 1048576. Default 65536.
        /// </summary>
        public int MaxBodyBytes
        {
            get { return _MaxBodyBytes; }
            set { _MaxBodyBytes = Require.Range(value, 0, 1048576, "requestHistory.maxBodyBytes"); }
        }
    }
}
