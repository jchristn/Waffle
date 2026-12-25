namespace Waffle.Hosting
{
    using System;
    using System.Net.Http;

    /// <summary>
    /// A transport that returns one handler for every endpoint. The caller keeps ownership of the handler.
    /// </summary>
    public class HandlerTransport : IHttpTransport
    {
        private readonly HttpMessageHandler _Handler;

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="handler">Handler. Not null.</param>
        public HandlerTransport(HttpMessageHandler handler)
        {
            ArgumentNullException.ThrowIfNull(handler);
            _Handler = handler;
        }

        /// <inheritdoc />
        public HttpMessageHandler GetHandler(Uri endpoint)
        {
            ArgumentNullException.ThrowIfNull(endpoint);
            return _Handler;
        }
    }
}
