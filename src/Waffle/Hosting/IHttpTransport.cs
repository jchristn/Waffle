namespace Waffle.Hosting
{
    using System;
    using System.Net.Http;

    /// <summary>
    /// Supplies the HTTP message handler for requests to model endpoints, so a host can use its own proxy, certificates,
    /// connection pool or test handler. Waffle never disposes a handler it gets here: whoever created it owns it.
    /// Implementations must be thread safe.
    /// </summary>
    public interface IHttpTransport
    {
        /// <summary>
        /// The handler for an endpoint. Called once for each subject.
        /// </summary>
        /// <param name="endpoint">Endpoint base URL.</param>
        /// <returns>Handler. Not null.</returns>
        HttpMessageHandler GetHandler(Uri endpoint);
    }
}
