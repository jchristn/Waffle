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
        private string? _Group = null;
        private RequestPurposeEnum _Purpose = RequestPurposeEnum.Subject;
        private LimiterScopeEnum _Scope = LimiterScopeEnum.Request;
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
        /// Whose work this is, such as the tenant of a server. Runs of one group may be told each other's ids, see
        /// <see cref="ISharedLease"/>. Runs of different groups, or of none, are never told anything about each other.
        /// Null, or not blank. Default null.
        /// </summary>
        /// <exception cref="ArgumentException">The value is empty or blank.</exception>
        public string? Group
        {
            get { return _Group; }
            set { _Group = value == null ? null : Guard.NotBlank(value); }
        }

        /// <summary>
        /// True to run alone on the host, for measurements that other traffic would distort. A limiter without exclusive
        /// places grants a normal one and says so with IConcurrencyLease.Exclusive.
        /// </summary>
        public bool Exclusive { get; set; } = false;

        /// <summary>
        /// What the lease will cover: one request (the default) or a whole run, which can take hours.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">Not a known value.</exception>
        public LimiterScopeEnum Scope
        {
            get { return _Scope; }
            set { _Scope = Guard.Defined(value); }
        }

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
