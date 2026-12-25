namespace Waffle.Runner.Policy
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Runtime.CompilerServices;
    using Waffle.Runner.Protocol;

    /// <summary>
    /// Host patterns in the policy: a host (any port), host:port, *.example.com (any host below it, not itself) or * for
    /// every host. IPv6 addresses are in brackets. Case is ignored. Thread safe.
    /// </summary>
    public static class RunnerHostPattern
    {
        /// <summary>
        /// Whether an address matches one of the patterns.
        /// </summary>
        /// <param name="uri">Absolute address. Not null.</param>
        /// <param name="patterns">Patterns. Not null.</param>
        /// <returns>True when one matches.</returns>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        public static bool Matches(Uri uri, IEnumerable<string> patterns)
        {
            ArgumentNullException.ThrowIfNull(uri);
            patterns = RunnerGuard.NoNulls(patterns, nameof(patterns));
            string host = uri.Host;
            string withPort = host + ":" + uri.Port.ToString(CultureInfo.InvariantCulture);
            return patterns.Any(p => p == "*" || String.Equals(p, host, StringComparison.OrdinalIgnoreCase) || String.Equals(p, withPort, StringComparison.OrdinalIgnoreCase)
                || p.StartsWith("*.", StringComparison.Ordinal) && host.EndsWith(p.Substring(1), StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>
        /// Whether a pattern has a valid form.
        /// </summary>
        /// <param name="pattern">Pattern, or null.</param>
        /// <returns>True when it is valid.</returns>
        public static bool IsValid(string? pattern)
        {
            if (String.IsNullOrEmpty(pattern) || pattern.Length > 260) return false;
            if (pattern == "*") return true;
            string text = pattern.StartsWith("*.", StringComparison.Ordinal) ? pattern.Substring(2) : pattern;
            if (text.Length < 1 || text.Any(c => !Char.IsAsciiLetterOrDigit(c) && !".-_:[]".Contains(c, StringComparison.Ordinal))) return false;
            Uri? uri;
            return Uri.TryCreate("http://" + text + "/", UriKind.Absolute, out uri) && uri.Host.Length > 0 && !text.EndsWith(':')
                && (text.StartsWith('[') || text.Count(c => c == ':') < 2);
        }

        internal static List<string> CheckAll(List<string>? value, [CallerMemberName] string name = "")
        {
            if (value == null) throw new ArgumentNullException(name);
            if (value.Count > 100) throw new ArgumentException(name + " must have at most 100 items.", name);
            foreach (string p in value) if (!IsValid(p)) throw new ArgumentException("'" + p + "' in " + name + " is not a host pattern. Use a host, host:port, *.example.com or *.", name);
            return value;
        }
    }
}
