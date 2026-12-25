namespace Waffle.Server.Core.Endpoints
{
    using System;
    using System.Collections.Generic;
    using System.Net;
    using System.Net.Http;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Exceptions;
    using Waffle.Server.Core.Errors;

    /// <summary>
    /// Checks every request, and follows redirects itself so that each new address is checked too.
    /// </summary>
    internal sealed class GuardedHandler : DelegatingHandler
    {
        private const int _MaxRedirects = 5;
        private readonly EndpointGuard _Guard;

        internal GuardedHandler(EndpointGuard guard, HttpMessageHandler inner) : base(inner)
        {
            _Guard = Require.NotNull(guard, nameof(guard));
        }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Require.NotNull(request, nameof(request));
            for (int redirects = 0; ; redirects++)
            {
                Uri from = Require.NotNull(request.RequestUri, "requestUri");
                try
                {
                    await _Guard.ResolveAsync(from, cancellationToken).ConfigureAwait(false);
                }
                catch (ServerException e)
                {
                    throw new SubjectException(e.Message, e);
                }
                HttpResponseMessage response = await base.SendAsync(request, cancellationToken).ConfigureAwait(false);
                Uri? to = Target(response, from);
                if (to == null) return response;
                HttpStatusCode status = response.StatusCode;
                response.Dispose();
                if (redirects >= _MaxRedirects) throw new SubjectException("The endpoint redirected more than " + _MaxRedirects + " times.");
                if (to.Scheme != from.Scheme && to.Scheme != Uri.UriSchemeHttps) throw new SubjectException("The endpoint redirected from https to " + to.Scheme + ".");
                request.RequestUri = to;
                bool repeat = status == HttpStatusCode.TemporaryRedirect || status == HttpStatusCode.PermanentRedirect;
                if (!repeat && request.Method != HttpMethod.Head)
                {
                    request.Method = HttpMethod.Get;
                    request.Content = null;
                }
                // Another origin must not receive the key, whatever header holds it.
                if (from.Scheme != to.Scheme || from.Host != to.Host || from.Port != to.Port) request.Headers.Clear();
            }
        }

        private static Uri? Target(HttpResponseMessage response, Uri from)
        {
            int status = (int)response.StatusCode;
            if (status != 301 && status != 302 && status != 303 && status != 307 && status != 308) return null;
            Uri? location = response.Headers.Location;
            if (location == null) return null;
            Uri to = location.IsAbsoluteUri ? location : new Uri(from, location);
            if (to.Scheme != Uri.UriSchemeHttp && to.Scheme != Uri.UriSchemeHttps) throw new SubjectException("The endpoint redirected to an address that is not http or https.");
            return to;
        }
    }
}
