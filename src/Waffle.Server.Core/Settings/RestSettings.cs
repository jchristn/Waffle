namespace Waffle.Server.Core.Settings
{
    using System.Collections.Generic;

    /// <summary>
    /// Settings: hTTP listener.
    /// </summary>
    public class RestSettings
    {
        private string _Hostname = "127.0.0.1";
        private int _Port = 8840;
        private long _MaxBodyBytes = 4194304;
        private long _MaxUploadBytes = 268435456;
        private List<string> _CorsOrigins = new List<string> { "http://127.0.0.1:8841", "http://localhost:8841" };
        private List<string> _TrustedProxies = new List<string>();

        /// <summary>
        /// Address to listen on. <c>0.0.0.0</c> listens on every address, which needs your own <c>security.masterKey</c>. Default 127.0.0.1.
        /// </summary>
        public string Hostname
        {
            get { return _Hostname; }
            set { _Hostname = SettingRules.Text(value, "rest.hostname"); }
        }

        /// <summary>
        /// Port. 0 picks a free port. Minimum 0, maximum 65535. Default 8840.
        /// </summary>
        public int Port
        {
            get { return _Port; }
            set { _Port = Require.Range(value, 0, 65535, "rest.port"); }
        }

        /// <summary>
        /// Largest JSON request body in bytes. Minimum 1024, maximum 1073741824. Default 4194304.
        /// </summary>
        public long MaxBodyBytes
        {
            get { return _MaxBodyBytes; }
            set { _MaxBodyBytes = Require.Range(value, 1024L, 1073741824L, "rest.maxBodyBytes"); }
        }

        /// <summary>
        /// Largest upload in bytes, for imports, suites and packs. Minimum 1024, maximum 2147483648. Default 268435456.
        /// </summary>
        public long MaxUploadBytes
        {
            get { return _MaxUploadBytes; }
            set { _MaxUploadBytes = Require.Range(value, 1024L, 2147483648L, "rest.maxUploadBytes"); }
        }

        /// <summary>
        /// Origins whose pages may call the API. <c>*</c> allows every origin. Default http://127.0.0.1:8841,http://localhost:8841.
        /// </summary>
        public List<string> CorsOrigins
        {
            get { return _CorsOrigins; }
            set { _CorsOrigins = Require.NoNulls(value, "rest.corsOrigins") ?? new List<string>(); }
        }

        /// <summary>
        /// Addresses of proxies whose <c>X-Forwarded-For</c> header is believed. Default empty.
        /// </summary>
        public List<string> TrustedProxies
        {
            get { return _TrustedProxies; }
            set { _TrustedProxies = Require.NoNulls(value, "rest.trustedProxies") ?? new List<string>(); }
        }
    }
}
