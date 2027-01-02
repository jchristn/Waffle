namespace Waffle.Server.Core.Settings
{
    using System;

    /// <summary>
    /// Publishing settings for sending Waffle benchmark results to waffletest.com (or another WaffleSaaS instance).
    /// </summary>
    public class PublishingSettings
    {
        private string _Endpoint = "https://waffletest.com";
        private string _ApiKey = String.Empty;
        private string _Visibility = "Public";
        private string _Label = String.Empty;
        private string _GpuModel = String.Empty;
        private string _HostingType = "Unknown";
        private int _GpuVramGb = 0;

        /// <summary>
        /// Whether publishing to waffletest.com is enabled. Default false.
        /// </summary>
        public bool Enabled { get; set; } = false;

        /// <summary>
        /// Target WaffleSaaS endpoint base URL. Default https://waffletest.com.
        /// </summary>
        public string Endpoint
        {
            get { return _Endpoint; }
            set { _Endpoint = String.IsNullOrWhiteSpace(value) ? "https://waffletest.com" : value.Trim().TrimEnd('/'); }
        }

        /// <summary>
        /// Bearer API key from waffletest.com. Empty when not configured.
        /// </summary>
        public string ApiKey
        {
            get { return _ApiKey; }
            set { _ApiKey = value?.Trim() ?? String.Empty; }
        }

        /// <summary>
        /// Automatically publish every completed run to waffletest.com. Default false.
        /// </summary>
        public bool AutoPublishAll { get; set; } = false;

        /// <summary>
        /// Default visibility for published runs: Public or Unlisted. Default Public.
        /// </summary>
        public string Visibility
        {
            get { return _Visibility; }
            set { _Visibility = String.IsNullOrWhiteSpace(value) ? "Public" : value.Trim(); }
        }

        /// <summary>
        /// Optional submitter label attached to published runs.
        /// </summary>
        public string Label
        {
            get { return _Label; }
            set { _Label = value?.Trim() ?? String.Empty; }
        }

        /// <summary>
        /// Optional GPU model metadata attached to published runs.
        /// </summary>
        public string GpuModel
        {
            get { return _GpuModel; }
            set { _GpuModel = value?.Trim() ?? String.Empty; }
        }

        /// <summary>
        /// Optional GPU VRAM in gigabytes (0 omits VRAM).
        /// </summary>
        public int GpuVramGb
        {
            get { return _GpuVramGb; }
            set { _GpuVramGb = Math.Clamp(value, 0, 65536); }
        }

        /// <summary>
        /// Hosting type metadata: Unknown, Local, Cloud, or SelfHosted. Default Unknown.
        /// </summary>
        public string HostingType
        {
            get { return _HostingType; }
            set { _HostingType = String.IsNullOrWhiteSpace(value) ? "Unknown" : value.Trim(); }
        }
    }
}
