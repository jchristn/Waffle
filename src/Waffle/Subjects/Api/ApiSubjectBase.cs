namespace Waffle.Subjects.Api
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics;
    using System.Globalization;
    using System.IO;
    using System.Linq;
    using System.Net.Http;
    using System.Net.Http.Headers;
    using System.Net.Sockets;
    using System.Text;
    using System.Text.Json;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Exceptions;
    using Waffle.Hosting;
    using Waffle.Reporting;
    using Waffle.Subjects;
    using Waffle.Subjects.Api.Streaming;
    using Waffle.Telemetry;

    /// <summary>
    /// Shared plumbing for API subjects: transport, authentication, timeouts, streaming, measurements and error
    /// classification. Thread safe: concurrent SendAsync calls are supported.
    /// </summary>
    public abstract class ApiSubjectBase : ISubject, ISecretHolder
    {
        private const int _MaxResponseBytes = 256 * 1024 * 1024;

        private static readonly string[] _KeptHeaders = new string[]
        {
            "content-type", "content-encoding", "server", "date", "via", "cf-ray", "retry-after", "server-timing", "openai-processing-ms", "openai-version",
            "request-id", "x-request-id", "x-goog-request-id", "x-amzn-requestid", "apim-request-id", "x-generation-id"
        };

        private readonly HttpClient _Http;
        private readonly bool _ReportsConnections;
        private readonly ApiSubjectOptions _Options;
        private readonly Uri _Endpoint;
        private readonly AuthModeEnum _AuthMode;
        private readonly string _AuthHeader;
        private readonly List<string?> _Secrets = new List<string?>();
        private volatile bool _StreamRefused = false;
        private bool _Disposed = false;

        /// <inheritdoc />
        public SubjectInfo Info { get; }

        /// <inheritdoc />
        public SubjectCapabilities Capabilities { get; }

        /// <summary>
        /// The options the subject was built with.
        /// </summary>
        protected ApiSubjectOptions Options
        {
            get { return _Options; }
        }

        /// <summary>
        /// Base URL in effect, without a trailing slash.
        /// </summary>
        protected string BaseUrl
        {
            get { return _Endpoint.AbsoluteUri.TrimEnd('/'); }
        }

        /// <summary>
        /// HTTP client on the configured transport. It adds no authentication.
        /// </summary>
        internal HttpClient Http
        {
            get { return _Http; }
        }

        /// <summary>
        /// Instantiate the subject.
        /// </summary>
        /// <param name="options">Options. Not null.</param>
        /// <param name="provider">Provider id for the report (openai, ollama, anthropic, gemini).</param>
        /// <param name="defaultEndpoint">Endpoint used when the options leave it null.</param>
        /// <param name="defaultAuth">Authentication used for AuthModeEnum.Default.</param>
        /// <param name="defaultAuthHeader">Header name used for header authentication when the options leave AuthHeader null, or null.</param>
        /// <exception cref="ArgumentNullException">Options is null.</exception>
        /// <exception cref="WaffleConfigurationException">Options are invalid.</exception>
        protected ApiSubjectBase(ApiSubjectOptions options, string provider, Uri defaultEndpoint, AuthModeEnum defaultAuth, string? defaultAuthHeader)
            : this(options, provider, defaultEndpoint, defaultAuth, defaultAuthHeader, null)
        {
        }

        /// <summary>
        /// Instantiate the subject, with a function that completes the endpoint of the options.
        /// </summary>
        private protected ApiSubjectBase(ApiSubjectOptions options, string provider, Uri defaultEndpoint, AuthModeEnum defaultAuth, string? defaultAuthHeader, Func<Uri, Uri>? complete)
        {
            ArgumentNullException.ThrowIfNull(options);
            ArgumentNullException.ThrowIfNull(defaultEndpoint);
            if (String.IsNullOrWhiteSpace(options.Model)) throw new WaffleConfigurationException("An API subject needs a model name.");
            if (options.TimeoutSeconds < 1 || options.TimeoutSeconds > 3600) throw new WaffleConfigurationException("TimeoutSeconds must be between 1 and 3600; got " + options.TimeoutSeconds + ".");
            if (options.Endpoint != null && !options.Endpoint.IsAbsoluteUri) throw new WaffleConfigurationException("The endpoint must be an absolute URL.");

            _Options = options;
            _Endpoint = options.Endpoint == null ? defaultEndpoint : complete == null ? options.Endpoint : complete(options.Endpoint);
            _AuthMode = options.AuthMode == AuthModeEnum.Default ? defaultAuth : options.AuthMode;
            _AuthHeader = !String.IsNullOrWhiteSpace(options.AuthHeader) ? options.AuthHeader : (defaultAuthHeader ?? "");
            if (_AuthMode == AuthModeEnum.Header && String.IsNullOrWhiteSpace(_AuthHeader))
                throw new WaffleConfigurationException("Header authentication needs an auth header name.");
            if (String.IsNullOrEmpty(options.ApiKey)) _AuthMode = AuthModeEnum.None;

            IHttpTransport transport = options.Transport ?? SharedHttpTransport.Instance;
            _ReportsConnections = transport is SharedHttpTransport;
            _Http = new HttpClient(transport.GetHandler(_Endpoint) ?? throw new WaffleConfigurationException("The HTTP transport returned no handler for " + _Endpoint.Host + "."), false)
            {
                Timeout = Timeout.InfiniteTimeSpan
            };

            _Secrets.Add(options.ApiKey);
            foreach (KeyValuePair<string, string> h in options.Headers) _Secrets.Add(h.Value);

            Info = new SubjectInfo
            {
                Access = AccessKindEnum.Api,
                Provider = provider,
                Endpoint = ReportRedactor.RemoveCredentials(BaseUrl),
                Model = options.Model,
                Auth = new AuthInfo
                {
                    Mode = AuthModeName(_AuthMode),
                    Source = _AuthMode == AuthModeEnum.None ? null : (options.ApiKeySource ?? "literal")
                },
                Tools = options.EnableTools ? "native" : "off"
            };
            Capabilities = new SubjectCapabilities
            {
                AttemptTimeout = true,
                MultiTurn = true,
                SimulatedTools = options.EnableTools,
                SandboxTools = false,
                TokenUsage = true
            };
        }

        /// <inheritdoc />
        public abstract Task<SubjectResponse> SendAsync(SubjectRequest request, CancellationToken token);

        /// <summary>
        /// Dispose the subject. The transport's handler stays alive for other subjects.
        /// </summary>
        public void Dispose()
        {
            Dispose(true);
            GC.SuppressFinalize(this);
        }

        /// <summary>
        /// Dispose pattern.
        /// </summary>
        /// <param name="disposing">True when called from Dispose.</param>
        protected virtual void Dispose(bool disposing)
        {
            if (_Disposed) return;
            _Disposed = true;
            if (disposing) _Http.Dispose();
        }

        IEnumerable<string> ISecretHolder.SecretValues
        {
            get { return _Secrets.Where(v => !String.IsNullOrEmpty(v)).Select(v => v!); }
        }

        /// <summary>
        /// POST a JSON body with authentication and extra headers, enforce the timeout, classify failures and parse
        /// the response.
        /// </summary>
        /// <param name="url">Absolute URL.</param>
        /// <param name="body">JSON body.</param>
        /// <param name="extraHeaders">Provider headers (for example anthropic-version), or null.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Parsed response; the caller disposes it.</returns>
        /// <exception cref="SubjectException">Transport, status or format failure.</exception>
        /// <exception cref="OperationCanceledException">Canceled by the caller.</exception>
        protected Task<JsonDocument> PostJsonAsync(string url, string body, Dictionary<string, string>? extraHeaders, CancellationToken token)
        {
            return DocumentAsync(new ApiCall { Url = url, Body = body, Headers = extraHeaders }, token);
        }

        /// <summary>
        /// GET a URL with authentication and the configured headers, and parse the JSON object it returns.
        /// </summary>
        /// <param name="url">Full URL.</param>
        /// <param name="extraHeaders">Provider headers, or null.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Parsed response; the caller disposes it.</returns>
        /// <exception cref="SubjectException">Transport, status or format failure.</exception>
        /// <exception cref="OperationCanceledException">Canceled by the caller.</exception>
        protected Task<JsonDocument> GetJsonAsync(string url, Dictionary<string, string>? extraHeaders, CancellationToken token)
        {
            return DocumentAsync(new ApiCall { Method = HttpMethod.Get, Url = url, Headers = extraHeaders }, token);
        }

        /// <summary>
        /// Headers every request to this provider needs besides authentication (for example anthropic-version).
        /// </summary>
        protected virtual Dictionary<string, string>? ProviderHeaders
        {
            get { return null; }
        }

        /// <summary>
        /// Address of the list of models.
        /// </summary>
        private protected virtual string ModelsUrl
        {
            get { return BaseUrl + "/models"; }
        }

        /// <summary>
        /// Ask the server which models it serves: GET {endpoint}/models, or {endpoint}/tags with Ollama's own API. OpenAI-compatible
        /// servers (including Ollama, vLLM and LM Studio) and Anthropic list ids under data[].id; Gemini and Ollama's own API list
        /// models[].name. Listing models is free on every provider.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Model ids, sorted.</returns>
        /// <exception cref="SubjectException">The server could not be reached or refused the request.</exception>
        public virtual async Task<List<string>> ListModelsAsync(CancellationToken token)
        {
            List<string> ids = new List<string>();
            using (JsonDocument doc = await GetJsonAsync(ModelsUrl, ProviderHeaders, token).ConfigureAwait(false))
            {
                JsonElement data = ApiJson.Get(doc.RootElement, "data");
                if (data.ValueKind == JsonValueKind.Array)
                {
                    foreach (JsonElement m in data.EnumerateArray())
                    {
                        string? id = ApiJson.GetString(m, "id");
                        if (!String.IsNullOrEmpty(id)) ids.Add(id);
                    }
                }
                JsonElement models = ApiJson.Get(doc.RootElement, "models");
                if (models.ValueKind == JsonValueKind.Array)
                {
                    foreach (JsonElement m in models.EnumerateArray())
                    {
                        string? name = ApiJson.GetString(m, "name") ?? ApiJson.GetString(m, "model");
                        if (String.IsNullOrEmpty(name)) continue;
                        if (name.StartsWith("models/", StringComparison.Ordinal)) name = name.Substring(7);
                        ids.Add(name);
                    }
                }
            }
            return ids.Distinct(StringComparer.Ordinal).OrderBy(i => i, StringComparer.OrdinalIgnoreCase).ToList();
        }

        /// <summary>
        /// Send a model request, streamed when the request asks for it. In Auto mode an endpoint that refuses streaming
        /// gets the request again without it, and is not asked to stream again.
        /// </summary>
        internal async Task<ApiExchange> ModelCallAsync(SubjectRequest request, Func<bool, ApiCall> build, Func<IStreamAssembler> assembler, CancellationToken token)
        {
            bool stream = request.Streaming == StreamingModeEnum.On || (request.Streaming == StreamingModeEnum.Auto && !_StreamRefused);
            bool refused = false;
            while (true)
            {
                ApiCall call = build(stream);
                call.Headers ??= ProviderHeaders;
                call.Assembler = stream ? assembler : null;
                call.AttemptTimeoutSeconds = request.AttemptTimeoutSeconds;
                call.FirstOutputTimeoutSeconds = request.FirstOutputTimeoutSeconds;
                call.IdleTimeoutSeconds = request.IdleTimeoutSeconds;
                call.Capture = request.CaptureContent;
                try
                {
                    ApiExchange ret = await SendCallAsync(call, token).ConfigureAwait(false);
                    ret.Exchange.StreamRefused = refused;
                    return ret;
                }
                catch (SubjectException ex) when (stream && request.Streaming == StreamingModeEnum.Auto && RefusesStreaming(ex))
                {
                    _StreamRefused = true;
                    refused = true;
                    stream = false;
                }
                catch (SubjectException ex) when (refused && ex.Exchange != null)
                {
                    ex.Exchange.StreamRefused = true;
                    throw;
                }
            }
        }

        /// <summary>
        /// Read a response with a provider's parser and attach the measurements, also when the parser rejects it.
        /// </summary>
        internal static SubjectResponse Read(ApiExchange exchange, Func<JsonElement, SubjectResponse> parse)
        {
            try
            {
                SubjectResponse ret = parse(exchange.Document.RootElement);
                ret.Exchange = exchange.Exchange;
                return ret;
            }
            catch (SubjectException ex)
            {
                ex.Exchange = exchange.Exchange;
                if (ex.Failure == SubjectFailureEnum.Unknown) ex.Failure = SubjectFailureEnum.MalformedResponse;
                throw;
            }
        }

        private static bool RefusesStreaming(SubjectException ex)
        {
            if (ex.Failure != SubjectFailureEnum.HttpStatus) return false;
            bool status = ex.StatusCode == 400 || ex.StatusCode == 404 || ex.StatusCode == 405 || ex.StatusCode == 415 || ex.StatusCode == 422 || ex.StatusCode == 501;
            return status && ex.Message.Contains("stream", StringComparison.OrdinalIgnoreCase);
        }

        private async Task<JsonDocument> DocumentAsync(ApiCall call, CancellationToken token)
        {
            ApiExchange exchange = await SendCallAsync(call, token).ConfigureAwait(false);
            return exchange.Document;
        }

        private async Task<ApiExchange> SendCallAsync(ApiCall call, CancellationToken token)
        {
            ObjectDisposedException.ThrowIf(_Disposed, this);
            string url = call.Url;
            if (_AuthMode == AuthModeEnum.Query)
                url = url + (url.Contains('?', StringComparison.Ordinal) ? "&" : "?") + "key=" + Uri.EscapeDataString(_Options.ApiKey ?? "");

            int timeoutSeconds = call.AttemptTimeoutSeconds ?? _Options.TimeoutSeconds;
            StreamClock clock = new StreamClock();
            SubjectExchange exchange = new SubjectExchange { Host = _Endpoint.Host + ":" + _Endpoint.Port.ToString(CultureInfo.InvariantCulture), StreamRequested = call.Assembler != null };
            if (call.Capture && call.Body != null) exchange.RequestBody = Scrub(call.Body);
            ConnectionTiming connection = new ConnectionTiming();
            long start = Stopwatch.GetTimestamp();
            try
            {
                using (HttpRequestMessage msg = new HttpRequestMessage(call.Method, url))
                using (CancellationTokenSource timeoutCts = new CancellationTokenSource(TimeSpan.FromSeconds(timeoutSeconds)))
                using (CancellationTokenSource silenceCts = new CancellationTokenSource())
                using (CancellationTokenSource linked = CancellationTokenSource.CreateLinkedTokenSource(token, timeoutCts.Token, silenceCts.Token))
                {
                    if (call.Assembler != null && call.FirstOutputTimeoutSeconds != null) silenceCts.CancelAfter(TimeSpan.FromSeconds(call.FirstOutputTimeoutSeconds.Value));
                    if (call.Body != null)
                    {
                        msg.Content = new StringContent(call.Body, new UTF8Encoding(false), "application/json");
                        exchange.RequestBytes = msg.Content.Headers.ContentLength ?? 0;
                    }
                    msg.Options.Set(ConnectionTiming.Key, connection);
                    ApplyAuth(msg);
                    if (call.Headers != null)
                        foreach (KeyValuePair<string, string> h in call.Headers) msg.Headers.TryAddWithoutValidation(h.Key, h.Value);
                    foreach (KeyValuePair<string, string> h in _Options.Headers) msg.Headers.TryAddWithoutValidation(h.Key, h.Value);
                    try
                    {
                        start = Stopwatch.GetTimestamp();
                        JsonDocument doc = await ExchangeAsync(call, msg, exchange, clock, start, silenceCts, linked.Token).ConfigureAwait(false);
                        return new ApiExchange(doc, exchange);
                    }
                    catch (OperationCanceledException ex) when (!token.IsCancellationRequested)
                    {
                        if (!silenceCts.IsCancellationRequested || timeoutCts.IsCancellationRequested)
                            throw new SubjectException(Info.Provider + " request timed out after " + timeoutSeconds + " seconds.", ex, null, true) { Failure = SubjectFailureEnum.Timeout };
                        if (!clock.Any)
                            throw new SubjectException(Info.Provider + " sent no output within " + call.FirstOutputTimeoutSeconds + " seconds.", ex, null, true) { Failure = SubjectFailureEnum.FirstOutputTimeout };
                        throw new SubjectException(Info.Provider + " stopped sending output for " + call.IdleTimeoutSeconds + " seconds.", ex, null, true) { Failure = SubjectFailureEnum.IdleTimeout };
                    }
                    catch (HttpRequestException ex)
                    {
                        throw new SubjectException(Info.Provider + " request failed: " + Scrub(ex.Message), ex, null, true) { Failure = SubjectFailureEnum.Connection, Unreachable = ConnectionFailure.IsUnreachable(ex) };
                    }
                    catch (IOException ex)
                    {
                        throw new SubjectException(Info.Provider + " connection failed: " + Scrub(ex.Message), ex, null, true) { Failure = SubjectFailureEnum.Connection, Unreachable = ConnectionFailure.IsUnreachable(ex) };
                    }
                    catch (SocketException ex)
                    {
                        throw new SubjectException(Info.Provider + " connection failed: " + Scrub(ex.Message), ex, null, true) { Failure = SubjectFailureEnum.Connection, Unreachable = ConnectionFailure.IsUnreachable(ex) };
                    }
                }
            }
            catch (SubjectException ex)
            {
                ex.Exchange = exchange;
                throw;
            }
            finally
            {
                exchange.TotalMs = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
                if (_ReportsConnections || connection.Opened) exchange.ConnectionOpened = connection.Opened;
                exchange.DnsMs = connection.DnsMs;
                exchange.ConnectMs = connection.ConnectMs;
                exchange.TlsMs = connection.TlsMs;
                clock.Fill(exchange, call.Capture);
            }
        }

        private async Task<JsonDocument> ExchangeAsync(ApiCall call, HttpRequestMessage msg, SubjectExchange exchange, StreamClock clock, long start, CancellationTokenSource silence, CancellationToken token)
        {
            using (HttpResponseMessage resp = await _Http.SendAsync(msg, HttpCompletionOption.ResponseHeadersRead, token).ConfigureAwait(false))
            {
                exchange.HeadersMs = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
                exchange.StatusCode = (int)resp.StatusCode;
                exchange.HttpVersion = resp.Version.ToString();
                KeepHeaders(resp, exchange);
                string? mediaType = resp.Content.Headers.ContentType?.MediaType;
                bool json = String.Equals(mediaType, "application/json", StringComparison.OrdinalIgnoreCase);
                // A proxy can call lines of JSON application/json, so with those only the content shows whether the response is streamed.
                bool streamed = call.Assembler != null && resp.IsSuccessStatusCode && (!json || call.Lines);
                // The silence limits describe streams only.
                if (!streamed) silence.CancelAfter(Timeout.InfiniteTimeSpan);
                MeasuredStream body = new MeasuredStream(await resp.Content.ReadAsStreamAsync(token).ConfigureAwait(false));
                try
                {
                    if (streamed)
                    {
                        exchange.Streamed = true;
                        return await ReadStreamAsync(call, body, json, exchange, clock, start, silence, token).ConfigureAwait(false);
                    }
                    string text = await ReadTextAsync(body, resp.Content.Headers.ContentType?.CharSet, token).ConfigureAwait(false);
                    if (call.Capture) exchange.ResponseBody = Scrub(text);
                    if (!resp.IsSuccessStatusCode) throw StatusError((int)resp.StatusCode, text, ReadRetryAfter(resp.Headers.RetryAfter));
                    return ParseObject(text, (int)resp.StatusCode);
                }
                finally
                {
                    exchange.ResponseBytes = body.Count;
                    if (body.FirstByteTimestamp != null) exchange.FirstByteMs = Stopwatch.GetElapsedTime(start, body.FirstByteTimestamp.Value).TotalMilliseconds;
                }
            }
        }

        private async Task<JsonDocument> ReadStreamAsync(ApiCall call, MeasuredStream body, bool json, SubjectExchange exchange, StreamClock clock, long start, CancellationTokenSource silence, CancellationToken token)
        {
            IStreamAssembler assembler = call.Assembler!();
            IStreamReader reader = call.Lines ? new JsonLineReader(body) : new SseReader(body);
            bool done = false;
            int count = 0;
            while (!done)
            {
                string? data = await reader.ReadAsync(token).ConfigureAwait(false);
                double at = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
                if (data == null) break;
                if (data == "[DONE]")
                {
                    done = true;
                    break;
                }
                if (String.IsNullOrWhiteSpace(data)) continue;
                using (JsonDocument? doc = call.Lines ? await ParseLineAsync(reader, data, count == 0, exchange.StatusCode ?? 200, token).ConfigureAwait(false) : ParseObject(data, exchange.StatusCode ?? 200))
                {
                    // The stream broke off within a line.
                    if (doc == null) break;
                    count++;
                    ThrowStreamError(doc.RootElement);
                    clock.Add(at, assembler.Accept(doc.RootElement), data.Length);
                }
                // Lines have no mark for the end besides the one in the last document.
                if (call.Lines && assembler.Complete) done = true;
                if (clock.Any) silence.CancelAfter(call.IdleTimeoutSeconds != null ? TimeSpan.FromSeconds(call.IdleTimeoutSeconds.Value) : Timeout.InfiniteTimeSpan);
            }
            if (json && count < 2)
            {
                exchange.Streamed = false;
                clock.Clear();
            }
            string text = assembler.Build().ToJsonString();
            if (call.Capture) exchange.ResponseBody = Scrub(text);
            if (!done && !assembler.Complete)
                throw new SubjectException(Info.Provider + " ended the stream before the response was complete.", exchange.StatusCode, true) { Failure = SubjectFailureEnum.StreamIncomplete };
            return ParseObject(text, exchange.StatusCode ?? 200);
        }

        // A line that is not JSON is the start of a document over several lines, the piece that arrived before a stream broke off, or wrong.
        // Returns null for the second.
        private async Task<JsonDocument?> ParseLineAsync(IStreamReader reader, string line, bool first, int code, CancellationToken token)
        {
            try
            {
                return ParseObject(line, code);
            }
            catch (SubjectException ex) when (ex.InnerException is JsonException)
            {
                StringBuilder all = new StringBuilder(line);
                bool more = false;
                string? next;
                while ((next = await reader.ReadAsync(token).ConfigureAwait(false)) != null)
                {
                    more = true;
                    if (!first) break;
                    if (all.Length + next.Length > _MaxResponseBytes)
                        throw new SubjectException(Info.Provider + " returned more than " + _MaxResponseBytes / 1048576 + " MB.", null, false) { Failure = SubjectFailureEnum.MalformedResponse };
                    all.Append('\n').Append(next);
                }
                if (!more && line.TrimStart().StartsWith('{')) return null;
                return ParseObject(all.ToString(), code);
            }
        }

        private void ThrowStreamError(JsonElement data)
        {
            JsonElement error = ApiJson.Get(data, "error");
            if (error.ValueKind != JsonValueKind.Object && error.ValueKind != JsonValueKind.String) return;
            string detail = error.ValueKind == JsonValueKind.String ? error.GetString() ?? "" : error.GetRawText();
            string type = (ApiJson.GetString(error, "type") ?? "") + " " + (ApiJson.GetString(error, "status") ?? "") + " " + (ApiJson.GetString(error, "code") ?? "");
            int? code = ApiJson.GetLong(error, "code") is long n && n >= 400 && n <= 599 ? (int)n : (int?)null;
            if (code == null)
            {
                if (type.Contains("overloaded", StringComparison.OrdinalIgnoreCase)) code = 529;
                else if (type.Contains("rate_limit", StringComparison.OrdinalIgnoreCase) || type.Contains("RESOURCE_EXHAUSTED", StringComparison.Ordinal)) code = 429;
                else if (type.Contains("timeout", StringComparison.OrdinalIgnoreCase)) code = 504;
                else if (type.Contains("invalid_request", StringComparison.OrdinalIgnoreCase)) code = 400;
                else if (type.Contains("api_error", StringComparison.OrdinalIgnoreCase) || type.Contains("server_error", StringComparison.OrdinalIgnoreCase)) code = 500;
            }
            throw new SubjectException(Info.Provider + " reported an error in the stream: " + ProcessRunner.Excerpt(Scrub(detail), 300), code, code == null || IsTransient(code.Value)) { Failure = SubjectFailureEnum.StreamError };
        }

        private SubjectException StatusError(int code, string text, TimeSpan? retryAfter)
        {
            if (ToolsUnsupportedException.Matches(code, text))
                return new ToolsUnsupportedException(Info.Provider + " says the model does not support tool calling (HTTP " + code + "): " + ProcessRunner.Excerpt(Scrub(text), 300), code) { Failure = SubjectFailureEnum.ToolsUnsupported };
            return new SubjectException(Info.Provider + " returned HTTP " + code + ": " + ProcessRunner.Excerpt(Scrub(text), 300), code, IsTransient(code), retryAfter) { Failure = SubjectFailureEnum.HttpStatus };
        }

        private JsonDocument ParseObject(string text, int code)
        {
            JsonDocument doc;
            try
            {
                doc = JsonText.Parse(text);
            }
            catch (JsonException ex)
            {
                throw new SubjectException(Info.Provider + " returned a malformed response: " + ProcessRunner.Excerpt(Scrub(text), 200), ex, code, false) { Failure = SubjectFailureEnum.MalformedResponse };
            }
            if (doc.RootElement.ValueKind == JsonValueKind.Object) return doc;
            doc.Dispose();
            throw new SubjectException(Info.Provider + " returned JSON that is not an object.", code, false) { Failure = SubjectFailureEnum.MalformedResponse };
        }

        private async Task<string> ReadTextAsync(MeasuredStream body, string? charset, CancellationToken token)
        {
            Encoding encoding = Encoding.UTF8;
            try
            {
                if (!String.IsNullOrEmpty(charset)) encoding = Encoding.GetEncoding(charset.Trim('"'));
            }
            catch (ArgumentException)
            {
                encoding = Encoding.UTF8;
            }
            using (MemoryStream ms = new MemoryStream())
            {
                byte[] buffer = new byte[81920];
                int read;
                while ((read = await body.ReadAsync(buffer.AsMemory(), token).ConfigureAwait(false)) > 0)
                {
                    if (ms.Length + read > _MaxResponseBytes)
                        throw new SubjectException(Info.Provider + " returned more than " + _MaxResponseBytes / 1048576 + " MB.", null, false) { Failure = SubjectFailureEnum.MalformedResponse };
                    ms.Write(buffer, 0, read);
                }
                ms.Position = 0;
                using (StreamReader reader = new StreamReader(ms, encoding, true)) return await reader.ReadToEndAsync(token).ConfigureAwait(false);
            }
        }

        private void KeepHeaders(HttpResponseMessage resp, SubjectExchange exchange)
        {
            foreach (KeyValuePair<string, IEnumerable<string>> h in resp.Headers.Concat(resp.Content.Headers))
            {
                bool rateLimit = h.Key.Contains("ratelimit", StringComparison.OrdinalIgnoreCase);
                if (rateLimit || _KeptHeaders.Contains(h.Key, StringComparer.OrdinalIgnoreCase)) exchange.ResponseHeaders[h.Key.ToLowerInvariant()] = Scrub(String.Join(", ", h.Value));
            }
            foreach (string name in new string[] { "request-id", "x-request-id", "x-goog-request-id", "x-amzn-requestid", "apim-request-id" })
            {
                string? id;
                if (exchange.ProviderRequestId == null && exchange.ResponseHeaders.TryGetValue(name, out id)) exchange.ProviderRequestId = id;
            }
        }

        private static bool IsTransient(int code)
        {
            return code == 429 || code == 500 || code == 502 || code == 503 || code == 504 || code == 529;
        }

        /// <summary>
        /// Replace secret values in text with ***.
        /// </summary>
        /// <param name="text">Text.</param>
        /// <returns>Scrubbed text.</returns>
        protected string Scrub(string? text)
        {
            return SecretScrubber.Scrub(text, _Secrets);
        }

        /// <summary>
        /// Validate a request common to every provider.
        /// </summary>
        /// <param name="request">Request.</param>
        /// <exception cref="ArgumentNullException">Request is null.</exception>
        protected static void ValidateRequest(SubjectRequest request)
        {
            ArgumentNullException.ThrowIfNull(request);
            ArgumentNullException.ThrowIfNull(request.Messages);
        }

        private void ApplyAuth(HttpRequestMessage msg)
        {
            string key = _Options.ApiKey ?? "";
            switch (_AuthMode)
            {
                case AuthModeEnum.Bearer:
                    msg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", key);
                    break;
                case AuthModeEnum.Header:
                    msg.Headers.TryAddWithoutValidation(_AuthHeader, key);
                    break;
                default:
                    break;
            }
        }

        private static TimeSpan? ReadRetryAfter(RetryConditionHeaderValue? value)
        {
            if (value == null) return null;
            if (value.Delta != null) return value.Delta;
            if (value.Date != null)
            {
                TimeSpan delta = value.Date.Value - DateTimeOffset.UtcNow;
                return delta < TimeSpan.Zero ? TimeSpan.Zero : delta;
            }
            return null;
        }

        private static string AuthModeName(AuthModeEnum mode)
        {
            switch (mode)
            {
                case AuthModeEnum.Bearer: return "bearer";
                case AuthModeEnum.Header: return "header";
                case AuthModeEnum.Query: return "query";
                default: return "none";
            }
        }
    }
}
