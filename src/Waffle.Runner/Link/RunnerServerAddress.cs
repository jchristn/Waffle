namespace Waffle.Runner.Link
{
    using System;
    using Waffle.Exceptions;
    using Waffle.Runner.Protocol;

    /// <summary>
    /// A checked server address. TLS is required unless the host is a loopback address or the user allowed otherwise.
    /// Immutable.
    /// </summary>
    public class RunnerServerAddress
    {
        /// <summary>
        /// Address of the server, ending in a slash.
        /// </summary>
        public Uri Server { get; }

        /// <summary>
        /// Address of the link (ws or wss).
        /// </summary>
        public Uri Link { get; }

        /// <summary>
        /// Address that exchanges a one-time token for a credential.
        /// </summary>
        public Uri Enrollment { get; }

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="server">Server address, for example https://waffle.example.com.</param>
        /// <param name="allowInsecure">Whether http is accepted for a host that is not loopback. Everything, including the credential, then crosses the network unprotected.</param>
        /// <exception cref="WaffleConfigurationException">The address is not usable, or needs TLS.</exception>
        public RunnerServerAddress(string? server, bool allowInsecure)
        {
            Uri? uri;
            if (String.IsNullOrWhiteSpace(server) || !Uri.TryCreate(server.Trim(), UriKind.Absolute, out uri) || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
                throw new WaffleConfigurationException("The server address must be an absolute http or https URL.");
            if (uri.UserInfo.Length > 0 || uri.Query.Length > 0 || uri.Fragment.Length > 0)
                throw new WaffleConfigurationException("The server address must not contain a user name, a password, a query or a fragment.");
            if (uri.Scheme == Uri.UriSchemeHttp && !uri.IsLoopback && !allowInsecure)
                throw new WaffleConfigurationException("The server address " + uri.GetLeftPart(UriPartial.Authority) + " does not use TLS. Use https, or pass --allow-insecure to send the credential and all results unprotected.");
            Server = new Uri(uri.GetLeftPart(UriPartial.Path).TrimEnd('/') + "/");
            Enrollment = new Uri(Server, RunnerProtocol.EnrollmentPath);
            UriBuilder link = new UriBuilder(new Uri(Server, RunnerProtocol.LinkPath));
            link.Scheme = uri.Scheme == Uri.UriSchemeHttps ? "wss" : "ws";
            link.Port = uri.Port;
            Link = link.Uri;
        }
    }
}
