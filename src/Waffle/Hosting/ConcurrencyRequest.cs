namespace Waffle.Hosting
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// What is about to run, for a concurrency limiter.
    /// </summary>
    public class ConcurrencyRequest
    {
        private string _Host = "";
        private RequestPurposeEnum _Purpose = RequestPurposeEnum.Subject;
        private IReadOnlyDictionary<string, string> _Labels = new Dictionary<string, string>(StringComparer.Ordinal);

        /// <summary>
        /// Key of the machine or service that does the work, for example api.example.com:443 or harness:codex.
        /// Not null.
        /// </summary>
        public string Host
        {
            get { return _Host; }
            set { _Host = Guard.NotNull(value); }
        }

        /// <summary>
        /// Purpose.
        /// </summary>
        public RequestPurposeEnum Purpose
        {
            get { return _Purpose; }
            set { _Purpose = Guard.Defined(value); }
        }

        /// <summary>
        /// Run id, or null.
        /// </summary>
        public string? RunId { get; set; }

        /// <summary>
        /// True to run alone on the host, for measurements that other traffic would distort.
        /// </summary>
        public bool Exclusive { get; set; } = false;

        /// <summary>
        /// Labels given on the evaluation request.
        /// Not null.
        /// </summary>
        public IReadOnlyDictionary<string, string> Labels
        {
            get { return _Labels; }
            set { _Labels = Guard.NotNull(value); }
        }

        /// <summary>
        /// Host key of an endpoint: host and port.
        /// </summary>
        /// <param name="endpoint">Endpoint URL, or null.</param>
        /// <param name="fallback">Key when the endpoint is missing or not a URL.</param>
        /// <returns>Key, in lower case.</returns>
        public static string HostOf(string? endpoint, string fallback)
        {
            ArgumentNullException.ThrowIfNull(fallback);
            Uri? uri;
            return endpoint != null && Uri.TryCreate(endpoint, UriKind.Absolute, out uri) && !String.IsNullOrEmpty(uri.Host)
                ? uri.Host.ToLowerInvariant() + ":" + uri.Port.ToString(System.Globalization.CultureInfo.InvariantCulture)
                : fallback;
        }
    }
}
