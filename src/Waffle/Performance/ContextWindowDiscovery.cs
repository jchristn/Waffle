namespace Waffle.Performance
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.Json;
    using System.Text.Json.Nodes;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Exceptions;
    using Waffle.Subjects;

    /// <summary>
    /// Asks an OpenAI-compatible server for the context it serves. The model list comes first, because every server has
    /// it; the lookups that only one kind of server answers follow until one gives a limit.
    /// </summary>
    internal sealed class ContextWindowDiscovery
    {
        private const int _LookupTimeoutSeconds = 10;

        private readonly string _BaseUrl;
        private readonly string _Root;
        private readonly string _Model;
        private readonly Func<string, string?, CancellationToken, Task<JsonDocument>> _Fetch;
        private readonly ContextWindowReport _Report = new ContextWindowReport();
        private string? _Unreachable = null;

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="baseUrl">Endpoint base URL without a trailing slash.</param>
        /// <param name="model">Model name.</param>
        /// <param name="fetch">Fetches a URL: POST when a body is given, else GET.</param>
        internal ContextWindowDiscovery(string baseUrl, string model, Func<string, string?, CancellationToken, Task<JsonDocument>> fetch)
        {
            ArgumentNullException.ThrowIfNull(baseUrl);
            ArgumentNullException.ThrowIfNull(model);
            ArgumentNullException.ThrowIfNull(fetch);
            _BaseUrl = baseUrl;
            _Root = new Uri(baseUrl).GetLeftPart(UriPartial.Authority);
            _Model = model;
            _Fetch = fetch;
        }

        internal async Task<ContextWindowReport> RunAsync(CancellationToken token)
        {
            await LookAsync(_BaseUrl + "/models", null, r => ContextWindowParser.Models(r, _Model, new Uri(_BaseUrl).AbsolutePath.TrimEnd('/') + "/models"), token).ConfigureAwait(false);
            if (!Done())
            {
                JsonObject show = new JsonObject();
                show["model"] = _Model;
                bool ollama = await LookAsync(_Root + "/api/show", show.ToJsonString(), ContextWindowParser.OllamaShow, token).ConfigureAwait(false);
                if (ollama) await LookAsync(_Root + "/api/ps", null, r => ContextWindowParser.OllamaLoaded(r, _Model), token).ConfigureAwait(false);
                if (!ollama && !Done()) await LookAsync(_Root + "/props", null, ContextWindowParser.LlamaProps, token).ConfigureAwait(false);
                if (!ollama && !Done()) await LookAsync(_Root + "/api/v0/models/" + Uri.EscapeDataString(_Model), null, r => ContextWindowParser.Model(r, "/api/v0/models"), token).ConfigureAwait(false);
                if (!ollama && !Done()) await LookAsync(_Root + "/info", null, ContextWindowParser.TextGenerationInfo, token).ConfigureAwait(false);
            }
            if (_Report.Findings.Count < 1) _Report.Reason = _Unreachable ?? "the endpoint does not report a context size for " + _Model;
            return _Report;
        }

        private bool Done()
        {
            return _Unreachable != null || _Report.Findings.Any(f => f.Kind == ContextWindowKindEnum.Served);
        }

        private async Task<bool> LookAsync(string url, string? body, Func<JsonElement, List<ContextWindowFinding>> parse, CancellationToken token)
        {
            using (CancellationTokenSource timeout = CancellationTokenSource.CreateLinkedTokenSource(token))
            {
                timeout.CancelAfter(TimeSpan.FromSeconds(_LookupTimeoutSeconds));
                try
                {
                    using (JsonDocument doc = await _Fetch(url, body, timeout.Token).ConfigureAwait(false))
                    {
                        List<ContextWindowFinding> found = parse(doc.RootElement);
                        _Report.Findings.AddRange(found);
                        return found.Count > 0;
                    }
                }
                catch (SubjectException ex)
                {
                    // A server without this route answers with an error, which is the normal case here.
                    if (ex.Failure == SubjectFailureEnum.Connection || ex.Failure == SubjectFailureEnum.Timeout) _Unreachable = "the endpoint could not be reached: " + ex.Message;
                    return false;
                }
                catch (OperationCanceledException) when (!token.IsCancellationRequested)
                {
                    _Unreachable = "the endpoint did not answer within " + _LookupTimeoutSeconds + " seconds";
                    return false;
                }
            }
        }
    }
}
