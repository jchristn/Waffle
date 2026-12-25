namespace Waffle.Server.Core.Endpoints
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Net;
    using System.Net.Sockets;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Server.Core.Errors;
    using Waffle.Server.Core.Settings;

    /// <summary>
    /// Decides which addresses the server may call for a subject. Cloud metadata services and link-local addresses are
    /// always refused, because they answer with credentials of the computer the server runs on. Loopback and private
    /// addresses are allowed, because many model servers run there.
    /// </summary>
    public sealed class EndpointGuard
    {
        private static readonly HashSet<string> _MetadataHosts = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "metadata.google.internal", "metadata.goog", "metadata", "instance-data", "instance-data.ec2.internal" };
        private static readonly HashSet<string> _MetadataAddresses = new HashSet<string>(StringComparer.Ordinal) { "169.254.169.254", "169.254.170.2", "100.100.100.200", "168.63.129.16", "192.0.0.192", "fd00:ec2::254", "fd20:ce::254" };
        private readonly SecuritySettings _Settings;
        private readonly Func<string, CancellationToken, Task<IPAddress[]>> _Resolve;

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="settings">Settings with the allowed hosts. Read at every check.</param>
        /// <param name="resolve">Resolves a host name, or null for the system resolver.</param>
        public EndpointGuard(SecuritySettings settings, Func<string, CancellationToken, Task<IPAddress[]>>? resolve = null)
        {
            _Settings = Require.NotNull(settings, nameof(settings));
            _Resolve = resolve ?? Dns.GetHostAddressesAsync;
        }

        /// <summary>
        /// Check the form of a URL and its host, without looking the host up.
        /// </summary>
        /// <param name="url">URL.</param>
        /// <returns>URL.</returns>
        /// <exception cref="ServerException"><c>validationFailed</c> or <c>endpointBlocked</c>.</exception>
        public Uri CheckUrl(string url)
        {
            Require.NotNull(url, nameof(url));
            if (!Uri.TryCreate(url, UriKind.Absolute, out Uri? uri) || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps) || uri.Host.Length < 1) throw ServerException.Invalid("endpoint", "invalid", "The endpoint must be an http or https URL.");
            if (uri.UserInfo.Length > 0) throw ServerException.Invalid("endpoint", "invalid", "The endpoint must not contain a user name or password. Store the key as a secret.");
            CheckHost(uri);
            return uri;
        }

        /// <summary>
        /// Check a URL and every address its host has now.
        /// </summary>
        /// <param name="uri">URL.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Addresses. Empty when the name cannot be looked up.</returns>
        /// <exception cref="ServerException"><c>endpointBlocked</c>.</exception>
        public async Task<IReadOnlyList<IPAddress>> ResolveAsync(Uri uri, CancellationToken token = default)
        {
            Require.NotNull(uri, nameof(uri));
            CheckHost(uri);
            return await ResolveAsync(uri.IdnHost, token).ConfigureAwait(false);
        }

        /// <summary>
        /// Look a host up and check every address.
        /// </summary>
        /// <param name="host">Host name or address.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Addresses. Empty when the name cannot be looked up.</returns>
        /// <exception cref="ServerException"><c>endpointBlocked</c>.</exception>
        public async Task<IReadOnlyList<IPAddress>> ResolveAsync(string host, CancellationToken token = default)
        {
            Require.NotBlank(host, nameof(host));
            if (IPAddress.TryParse(host.Trim('[', ']'), out IPAddress? literal))
            {
                CheckAddress(literal, host);
                return new List<IPAddress> { literal };
            }
            IPAddress[] found;
            try
            {
                found = await _Resolve(host, token).ConfigureAwait(false);
            }
            catch (SocketException)
            {
                return new List<IPAddress>();
            }
            // One bad address is enough, because the client may pick any of them.
            foreach (IPAddress address in found) CheckAddress(address, host);
            return found;
        }

        /// <summary>
        /// Why an address may not be called.
        /// </summary>
        /// <param name="address">Address.</param>
        /// <returns><c>metadata</c>, <c>linkLocal</c>, <c>unspecified</c> or <c>multicast</c>, or null when it may be called.</returns>
        public static string? Refusal(IPAddress address)
        {
            Require.NotNull(address, nameof(address));
            if (address.IsIPv4MappedToIPv6) address = address.MapToIPv4();
            byte[] bytes = address.GetAddressBytes();
            if (bytes.Length == 16)
            {
                // Addresses that carry an IPv4 address: NAT64 (64:ff9b::/96), 6to4 (2002::/16) and the old compatible form (::/96).
                bool nat64 = bytes[0] == 0 && bytes[1] == 0x64 && bytes[2] == 0xff && bytes[3] == 0x9b && bytes.Skip(4).Take(8).All(b => b == 0);
                bool compatible = bytes.Take(12).All(b => b == 0) && !address.Equals(IPAddress.IPv6Any) && !address.Equals(IPAddress.IPv6Loopback);
                if (nat64 || compatible) return Refusal(new IPAddress(bytes.Skip(12).ToArray()));
                if (bytes[0] == 0x20 && bytes[1] == 0x02) return Refusal(new IPAddress(bytes.Skip(2).Take(4).ToArray()));
                address = new IPAddress(bytes);
            }
            if (_MetadataAddresses.Contains(address.ToString())) return "metadata";
            if (bytes.Length == 4)
            {
                if (bytes[0] == 169 && bytes[1] == 254) return "linkLocal";
                if (bytes[0] == 0) return "unspecified";
                return bytes[0] >= 224 ? "multicast" : null;
            }
            if (address.IsIPv6LinkLocal) return "linkLocal";
            if (address.Equals(IPAddress.IPv6Any)) return "unspecified";
            return address.IsIPv6Multicast ? "multicast" : null;
        }

        private static ServerException Blocked(string host, string reason)
        {
            return new ServerException(ErrorCodes.EndpointBlocked, "The server does not call " + host + " (" + reason + ").").With("host", host).With("reason", reason);
        }

        private static void CheckAddress(IPAddress address, string host)
        {
            string? reason = Refusal(address);
            if (reason != null) throw Blocked(host, reason);
        }

        private void CheckHost(Uri uri)
        {
            string host = uri.IdnHost.TrimEnd('.');
            if (_MetadataHosts.Contains(host)) throw Blocked(host, "metadata");
            if (IPAddress.TryParse(host.Trim('[', ']'), out IPAddress? literal)) CheckAddress(literal, host);
            List<string> allowed = _Settings.AllowedEndpointHosts;
            if (allowed.Count > 0 && !allowed.Any(a => Matches(a, host))) throw Blocked(host, "notAllowed");
        }

        private static bool Matches(string pattern, string host)
        {
            return pattern.StartsWith("*.", StringComparison.Ordinal) ? host.EndsWith(pattern.Substring(1), StringComparison.OrdinalIgnoreCase) : String.Equals(pattern, host, StringComparison.OrdinalIgnoreCase);
        }
    }
}
