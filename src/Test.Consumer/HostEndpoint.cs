namespace Test.Consumer
{
    using System;
    using System.Net;
    using System.Net.Http;
    using System.Text;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Hosting;

    /// <summary>
    /// The host's own HTTP handler, playing an OpenAI-compatible endpoint without a network.
    /// </summary>
    internal sealed class HostEndpoint : HttpMessageHandler, IHttpTransport
    {
        private int _Requests = 0;

        internal int Requests
        {
            get { return Volatile.Read(ref _Requests); }
        }

        internal bool Disposed { get; private set; } = false;

        public HttpMessageHandler GetHandler(Uri endpoint)
        {
            ArgumentNullException.ThrowIfNull(endpoint);
            return this;
        }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(request);
            // A run also asks where servers tell their context window. This one has nothing to say, and that is no request to the model.
            if (request.RequestUri?.AbsolutePath.EndsWith("/chat/completions", StringComparison.Ordinal) != true) return new HttpResponseMessage(HttpStatusCode.NotFound);
            Interlocked.Increment(ref _Requests);
            string body = request.Content == null ? "" : await request.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            string answer = body.Contains("capital of France", StringComparison.Ordinal) ? "ANSWER: Paris" : "ANSWER: unsure";
            string reply = "{\"model\":\"host-model\",\"choices\":[{\"finish_reason\":\"stop\",\"message\":{\"content\":\"" + answer + "\"}}],\"usage\":{\"prompt_tokens\":12,\"completion_tokens\":4}}";
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(reply, Encoding.UTF8, "application/json") };
        }

        protected override void Dispose(bool disposing)
        {
            Disposed = true;
            base.Dispose(disposing);
        }
    }
}
