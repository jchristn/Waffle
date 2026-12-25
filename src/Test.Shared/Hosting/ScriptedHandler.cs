namespace Test.Shared.Hosting
{
    using System;
    using System.Collections.Generic;
    using System.Net;
    using System.Net.Http;
    using System.Threading;
    using System.Threading.Tasks;

    /// <summary>
    /// An HTTP handler that answers from a function and records the requests. For one request at a time.
    /// </summary>
    public sealed class ScriptedHandler : HttpMessageHandler
    {
        private readonly Func<int, HttpResponseMessage> _Reply;

        /// <summary>
        /// Request bodies, in order.
        /// </summary>
        public List<string> Bodies { get; } = new List<string>();

        /// <summary>
        /// Request URLs, in order.
        /// </summary>
        public List<string> Urls { get; } = new List<string>();

        /// <summary>
        /// Whether the handler was disposed.
        /// </summary>
        public bool Disposed { get; private set; } = false;

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="reply">Reply for the zero-based request number. Not null.</param>
        public ScriptedHandler(Func<int, HttpResponseMessage> reply)
        {
            ArgumentNullException.ThrowIfNull(reply);
            _Reply = reply;
        }

        /// <summary>
        /// Build a response.
        /// </summary>
        /// <param name="status">HTTP status, 100 to 599.</param>
        /// <param name="mediaType">Content type. Not null.</param>
        /// <param name="chunks">Body. Not null.</param>
        /// <returns>Response.</returns>
        public static HttpResponseMessage Reply(int status, string mediaType, IEnumerable<ScriptedChunk> chunks)
        {
            ArgumentNullException.ThrowIfNull(mediaType);
            ArgumentOutOfRangeException.ThrowIfLessThan(status, 100);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(status, 599);
            StreamContent content = new StreamContent(new ScriptedStream(chunks));
            content.Headers.TryAddWithoutValidation("Content-Type", mediaType);
            return new HttpResponseMessage((HttpStatusCode)status) { Content = content };
        }

        /// <inheritdoc />
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(request);
            int n = Bodies.Count;
            Urls.Add(request.RequestUri?.ToString() ?? "");
            Bodies.Add(request.Content == null ? "" : await request.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false));
            return _Reply(n);
        }

        /// <inheritdoc />
        protected override void Dispose(bool disposing)
        {
            Disposed = true;
            base.Dispose(disposing);
        }
    }
}
