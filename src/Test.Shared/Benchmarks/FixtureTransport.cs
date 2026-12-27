namespace Test.Shared.Benchmarks
{
    using System;
    using System.Collections.Generic;
    using System.Net;
    using System.Net.Http;
    using Test.Shared.Hosting;
    using Waffle.Hosting;

    /// <summary>
    /// Serves files from memory by address, and counts the requests.
    /// </summary>
    internal sealed class FixtureTransport : IHttpTransport
    {
        private readonly Dictionary<string, byte[]> _Files;

        internal int Requests { get; private set; } = 0;

        internal FixtureTransport(Dictionary<string, byte[]> files)
        {
            _Files = files;
        }

        public HttpMessageHandler GetHandler(Uri endpoint)
        {
            return new ScriptedHandler(n =>
            {
                Requests++;
                byte[]? content;
                return _Files.TryGetValue(endpoint.AbsoluteUri, out content) ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(content) } : new HttpResponseMessage(HttpStatusCode.NotFound);
            });
        }
    }
}
