namespace Waffle.Runner.Execution
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Net.Http;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Runner.Protocol;

    /// <summary>
    /// Ends a response, streamed or not, that grows beyond a limit after decompression. The server chooses the endpoint, so
    /// without it one endless reply could use up the memory of this computer.
    /// </summary>
    internal sealed class RunnerSizeHandler : DelegatingHandler
    {
        private readonly long _MaxBytes;

        internal RunnerSizeHandler(HttpMessageHandler inner, long maxBytes) : base(RunnerGuard.NotNull(inner, nameof(inner)))
        {
            _MaxBytes = RunnerGuard.Range(maxBytes, 1, Int64.MaxValue, nameof(maxBytes));
        }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            HttpResponseMessage response = await base.SendAsync(request, cancellationToken).ConfigureAwait(false);
            try
            {
                HttpContent whole = response.Content;
                StreamContent limited = new StreamContent(new RunnerSizeStream(await whole.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false), _MaxBytes));
                foreach (KeyValuePair<string, IEnumerable<string>> header in whole.Headers) limited.Headers.TryAddWithoutValidation(header.Key, header.Value);
                response.Content = limited;
                return response;
            }
            catch
            {
                response.Dispose();
                throw;
            }
        }
    }
}
