namespace Waffle.Performance
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Net.Http;
    using System.Text.Json;
    using System.Text.Json.Nodes;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Exceptions;
    using Waffle.Reporting;
    using Waffle.Subjects;

    /// <summary>
    /// Asks an OpenAI-compatible server for the context it serves: vLLM, OpenRouter, Ollama, llama.cpp, LM Studio and
    /// text-generation-inference. The model list comes first, because every server has it; the lookups that only one kind of
    /// server answers follow until one gives a limit. No tokens are used.
    /// A subject of a host's own can use it to implement <see cref="IContextWindowSource"/>. Thread safe.
    /// </summary>
    public sealed class ContextWindowDiscovery
    {
        private const int _LookupTimeoutSeconds = 10;
        private const int _LoadTimeoutSeconds = 600;

        private readonly string _BaseUrl;
        private readonly string _Root;
        private readonly string _Model;
        private readonly bool _Native;
        private readonly Func<Uri, string?, CancellationToken, Task<JsonDocument>> _Fetch;

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="endpoint">Endpoint base URL, for example http://localhost:11434/v1. Absolute, http or https. A query is
        /// not used.</param>
        /// <param name="model">Model name. Not empty.</param>
        /// <param name="fetch">Fetches a URL on the endpoint's host with the caller's own client and authentication: POST with a
        /// JSON body when one is given, else GET. It returns the JSON document, which is disposed here, and throws for any
        /// other answer. A SubjectException whose Failure is Connection or Timeout, or an HttpRequestException without a
        /// status, means that the host cannot be reached and ends the search; other SubjectException, HttpRequestException
        /// and JsonException mean that the server does not have this route. Further exceptions are passed on.</param>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        /// <exception cref="ArgumentException">The endpoint is not an absolute http or https URL, or the model is empty.</exception>
        public ContextWindowDiscovery(Uri endpoint, string model, Func<Uri, string?, CancellationToken, Task<JsonDocument>> fetch)
            : this(endpoint, model, fetch, false)
        {
        }

        private ContextWindowDiscovery(Uri endpoint, string model, Func<Uri, string?, CancellationToken, Task<JsonDocument>> fetch, bool native)
        {
            ArgumentNullException.ThrowIfNull(endpoint);
            ArgumentException.ThrowIfNullOrWhiteSpace(model);
            ArgumentNullException.ThrowIfNull(fetch);
            if (!endpoint.IsAbsoluteUri || (endpoint.Scheme != Uri.UriSchemeHttp && endpoint.Scheme != Uri.UriSchemeHttps))
                throw new ArgumentException("The endpoint must be an absolute http or https URL.", nameof(endpoint));
            _BaseUrl = endpoint.GetLeftPart(UriPartial.Path).TrimEnd('/');
            _Root = native ? _BaseUrl : endpoint.GetLeftPart(UriPartial.Authority);
            _Model = model;
            _Fetch = fetch;
            _Native = native;
        }

        /// <summary>
        /// A search in Ollama's own API only, because a gateway for it passes no other routes.
        /// </summary>
        /// <param name="endpoint">Address without /api at the end.</param>
        /// <param name="model">Model name. Not empty.</param>
        /// <param name="fetch">Fetches a URL, as for the constructor.</param>
        /// <returns>Search.</returns>
        internal static ContextWindowDiscovery ForOllama(Uri endpoint, string model, Func<Uri, string?, CancellationToken, Task<JsonDocument>> fetch)
        {
            return new ContextWindowDiscovery(endpoint, model, fetch, true);
        }

        /// <summary>
        /// Ask the endpoint. Each lookup may take 10 seconds.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Report. Without findings it carries a reason.</returns>
        /// <exception cref="OperationCanceledException">Canceled.</exception>
        public Task<ContextWindowReport> RunAsync(CancellationToken token)
        {
            return RunAsync(false, token);
        }

        /// <summary>
        /// Ask the endpoint, and let Ollama load the model first when it has not. Ollama chooses the window when it loads a model, from its
        /// settings and the memory of the computer, so before that it can only tell the most the model supports. Loading uses no
        /// tokens and may take 10 minutes. Other servers are asked as in <see cref="RunAsync(CancellationToken)"/>.
        /// </summary>
        /// <param name="load">Whether the model may be loaded.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Report. Without findings it carries a reason.</returns>
        /// <exception cref="OperationCanceledException">Canceled.</exception>
        public async Task<ContextWindowReport> RunAsync(bool load, CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            ContextWindowReport report = new ContextWindowReport();
            if (!_Native) await LookAsync(report, _BaseUrl + "/models", null, r => ContextWindowParser.Models(r, _Model, new Uri(_BaseUrl).AbsolutePath.TrimEnd('/') + "/models"), _LookupTimeoutSeconds, token).ConfigureAwait(false);
            if (!Done(report))
            {
                JsonObject show = new JsonObject();
                show["model"] = _Model;
                bool ollama = await LookAsync(report, _Root + "/api/show", show.ToJsonString(), ContextWindowParser.OllamaShow, _LookupTimeoutSeconds, token).ConfigureAwait(false);
                if (ollama || (_Native && !Done(report))) await LookAsync(report, _Root + "/api/ps", null, r => ContextWindowParser.OllamaLoaded(r, _Model), _LookupTimeoutSeconds, token).ConfigureAwait(false);
                if (ollama && load && !Done(report))
                {
                    // Without a prompt, this route loads the model and writes nothing. What goes wrong here will go wrong in the run too.
                    // A gateway for Ollama's own API passes the route of a chat for certain; without messages it does the same.
                    JsonObject generate = new JsonObject();
                    generate["model"] = _Model;
                    if (_Native) generate["messages"] = new JsonArray();
                    generate["stream"] = false;
                    ContextWindowReport loading = new ContextWindowReport();
                    await LookAsync(loading, _Root + (_Native ? "/api/chat" : "/api/generate"), generate.ToJsonString(), r => new List<ContextWindowFinding>(), _LoadTimeoutSeconds, token).ConfigureAwait(false);
                    if (loading.Reason == null) await LookAsync(report, _Root + "/api/ps", null, r => ContextWindowParser.OllamaLoaded(r, _Model), _LookupTimeoutSeconds, token).ConfigureAwait(false);
                }
                if (!_Native && !ollama && !Done(report)) await LookAsync(report, _Root + "/props", null, ContextWindowParser.LlamaProps, _LookupTimeoutSeconds, token).ConfigureAwait(false);
                if (!_Native && !ollama && !Done(report)) await LookAsync(report, _Root + "/api/v0/models/" + Uri.EscapeDataString(_Model), null, r => ContextWindowParser.Model(r, "/api/v0/models"), _LookupTimeoutSeconds, token).ConfigureAwait(false);
                if (!_Native && !ollama && !Done(report)) await LookAsync(report, _Root + "/info", null, ContextWindowParser.TextGenerationInfo, _LookupTimeoutSeconds, token).ConfigureAwait(false);
            }
            if (report.Findings.Count > 0) Explain(report, null);
            else if (report.Reason == null) Explain(report, PerformanceMessages.ContextNotReported(_Model));
            return report;
        }

        private static void Explain(ContextWindowReport report, ReportMessage? message)
        {
            report.Reason = message?.Text;
            report.Message = message;
        }

        private static bool Done(ContextWindowReport report)
        {
            return report.Reason != null || report.Findings.Any(f => f.Kind == ContextWindowKindEnum.Served);
        }

        private async Task<bool> LookAsync(ContextWindowReport report, string url, string? body, Func<JsonElement, List<ContextWindowFinding>> parse, int seconds, CancellationToken token)
        {
            using (CancellationTokenSource timeout = CancellationTokenSource.CreateLinkedTokenSource(token))
            {
                timeout.CancelAfter(TimeSpan.FromSeconds(seconds));
                try
                {
                    using (JsonDocument? doc = await _Fetch(new Uri(url), body, timeout.Token).ConfigureAwait(false))
                    {
                        if (doc == null) return false;
                        List<ContextWindowFinding> found = parse(doc.RootElement);
                        report.Findings.AddRange(found);
                        return found.Count > 0;
                    }
                }
                catch (SubjectException ex)
                {
                    // A server without this route answers with an error, which is the normal case here.
                    if (ex.Failure == SubjectFailureEnum.Connection || ex.Failure == SubjectFailureEnum.Timeout) Explain(report, PerformanceMessages.ContextNotReached(ex.Message));
                    return false;
                }
                catch (HttpRequestException ex)
                {
                    if (ex.StatusCode == null) Explain(report, PerformanceMessages.ContextNotReached(ex.Message));
                    return false;
                }
                catch (JsonException)
                {
                    return false;
                }
                catch (OperationCanceledException) when (!token.IsCancellationRequested)
                {
                    Explain(report, PerformanceMessages.ContextNoAnswer(seconds));
                    return false;
                }
            }
        }
    }
}
