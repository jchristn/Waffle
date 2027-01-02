namespace Waffle.Server.Core.Requests
{
    using System;

    /// <summary>
    /// Request body for POST /api/v1/runs/{id}/publish to publish a run to waffletest.com.
    /// All fields are optional and fall back to server publishing settings.
    /// </summary>
    public class PublishRunToSaaSRequest
    {
        private double? _GpuVramGb = null;

        /// <summary>
        /// Optional target WaffleSaaS base URL override.
        /// </summary>
        public string? Endpoint { get; set; } = null;

        /// <summary>
        /// Optional visibility override (Public or Unlisted).
        /// </summary>
        public string? Visibility { get; set; } = null;

        /// <summary>
        /// Optional submitter label override.
        /// </summary>
        public string? Label { get; set; } = null;

        /// <summary>
        /// Optional notes attached to the published run.
        /// </summary>
        public string? Notes { get; set; } = null;

        /// <summary>
        /// Optional GPU model override.
        /// </summary>
        public string? GpuModel { get; set; } = null;

        /// <summary>
        /// Optional GPU VRAM in GB override (0 to 65536).
        /// </summary>
        public double? GpuVramGb
        {
            get { return _GpuVramGb; }
            set
            {
                if (value.HasValue && (Double.IsNaN(value.Value) || value.Value < 0 || value.Value > 65536))
                {
                    throw new ArgumentOutOfRangeException(nameof(value), "GpuVramGb must be between 0 and 65536.");
                }

                _GpuVramGb = value;
            }
        }

        /// <summary>
        /// Optional hosting type override (Local, Cloud, SelfHosted).
        /// </summary>
        public string? HostingType { get; set; } = null;
    }
}
