namespace Waffle.Server.Core.Responses
{
    using System;

    /// <summary>
    /// Current waffletest.com publishing configuration status (never exposes the API key).
    /// </summary>
    public class PublishingStatusResponse
    {
        private string _Endpoint = "https://waffletest.com";
        private string _SignupUrl = "https://waffletest.com/signup";
        private string _Visibility = "Public";

        /// <summary>
        /// Whether publishing is enabled in server settings.
        /// </summary>
        public bool Enabled { get; set; } = false;

        /// <summary>
        /// Whether a bearer API key is configured.
        /// </summary>
        public bool Configured { get; set; } = false;

        /// <summary>
        /// Whether completed runs are published automatically.
        /// </summary>
        public bool AutoPublishAll { get; set; } = false;

        /// <summary>
        /// Target WaffleSaaS base URL.
        /// </summary>
        public string Endpoint
        {
            get { return _Endpoint; }
            set { _Endpoint = Require.NotNull(value, nameof(value)); }
        }

        /// <summary>
        /// Sign-up URL for creating a waffletest.com account and API key.
        /// </summary>
        public string SignupUrl
        {
            get { return _SignupUrl; }
            set { _SignupUrl = Require.NotNull(value, nameof(value)); }
        }

        /// <summary>
        /// Default visibility for published runs.
        /// </summary>
        public string Visibility
        {
            get { return _Visibility; }
            set { _Visibility = Require.NotNull(value, nameof(value)); }
        }
    }
}
