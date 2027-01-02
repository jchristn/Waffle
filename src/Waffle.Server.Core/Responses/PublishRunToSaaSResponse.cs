namespace Waffle.Server.Core.Responses
{
    using System;

    /// <summary>
    /// Result of publishing a local Waffle run to waffletest.com.
    /// </summary>
    public class PublishRunToSaaSResponse
    {
        private string _RunId = String.Empty;
        private string _Endpoint = String.Empty;

        /// <summary>
        /// Local Waffle run identifier.
        /// </summary>
        public string RunId
        {
            get { return _RunId; }
            set { _RunId = Require.NotNull(value, nameof(value)); }
        }

        /// <summary>
        /// Whether the publish request succeeded.
        /// </summary>
        public bool Published { get; set; } = false;

        /// <summary>
        /// Target WaffleSaaS endpoint URL.
        /// </summary>
        public string Endpoint
        {
            get { return _Endpoint; }
            set { _Endpoint = Require.NotNull(value, nameof(value)); }
        }

        /// <summary>
        /// Remote published run identifier returned by waffletest.com.
        /// </summary>
        public string? RemoteRunId { get; set; } = null;

        /// <summary>
        /// Public URL for the published run on waffletest.com.
        /// </summary>
        public string? PublicUrl { get; set; } = null;

        /// <summary>
        /// Error message when Published is false.
        /// </summary>
        public string? Error { get; set; } = null;
    }
}
