namespace Waffle.Hosting
{
    using System.Net.Http;

    /// <summary>
    /// How long opening a connection took. Filled by SharedHttpTransport for the request that opened the connection;
    /// a request on a pooled connection has no values.
    /// </summary>
    public class ConnectionTiming
    {
        private double? _DnsMs = null;
        private double? _ConnectMs = null;
        private double? _TlsMs = null;
        private long _ConnectedTimestamp = default;

        /// <summary>
        /// Key under which a request carries its timing.
        /// </summary>
        public static readonly HttpRequestOptionsKey<ConnectionTiming> Key = new HttpRequestOptionsKey<ConnectionTiming>("waffle.connection");

        /// <summary>
        /// True when this request opened a connection.
        /// </summary>
        public bool Opened { get; set; } = false;

        /// <summary>
        /// Name lookup in milliseconds, or null.
        /// </summary>
        public double? DnsMs
        {
            get { return _DnsMs; }
            set { _DnsMs = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// TCP connection in milliseconds, or null.
        /// </summary>
        public double? ConnectMs
        {
            get { return _ConnectMs; }
            set { _ConnectMs = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// TLS handshake in milliseconds, or null for plain HTTP.
        /// </summary>
        public double? TlsMs
        {
            get { return _TlsMs; }
            set { _TlsMs = Guard.AtLeastZero(value); }
        }

        internal long ConnectedTimestamp
        {
            get { return _ConnectedTimestamp; }
            set { _ConnectedTimestamp = Guard.AtLeastZero(value); }
        }
    }
}
