namespace Waffle.Subjects.Api
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Net;
    using System.Net.Http;
    using System.Net.Http.Headers;
    using System.Net.Sockets;
    using System.Text;
    using System.Text.Json;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Exceptions;
    using Waffle.Subjects;

    /// <summary>
    /// Shared plumbing for API subjects: one pooled HttpClient for every subject, authentication, per-request timeout
    /// and error classification. Thread safe: concurrent SendAsync calls are supported.
    /// </summary>
    public abstract class ApiSubjectBase : ISubject
    {
        private static readonly HttpClient _Http = new HttpClient(new SocketsHttpHandler
        {
            PooledConnectionLifetime = TimeSpan.FromMinutes(5),
            AutomaticDecompression = DecompressionMethods.All,
            MaxConnectionsPerServer = 256
        })
        {
            Timeout = Timeout.InfiniteTimeSpan
        };

        private readonly ApiSubjectOptions _Options;
        private readonly Uri _Endpoint;
        private readonly AuthModeEnum _AuthMode;
        private readonly string _AuthHeader;
        private readonly List<string?> _Secrets = new List<string?>();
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
        /// Instantiate the subject.
        /// </summary>
        /// <param name="options">Options. Not null.</param>
        /// <param name="provider">Provider id for the report (openai, anthropic, gemini).</param>
        /// <param name="defaultEndpoint">Endpoint used when the options leave it null.</param>
        /// <param name="defaultAuth">Authentication used for AuthModeEnum.Default.</param>
        /// <param name="defaultAuthHeader">Header name used for header authentication when the options leave AuthHeader null, or null.</param>
        /// <exception cref="ArgumentNullException">Options is null.</exception>
        /// <exception cref="WaffleConfigurationException">Options are invalid.</exception>
        protected ApiSubjectBase(ApiSubjectOptions options, string provider, Uri defaultEndpoint, AuthModeEnum defaultAuth, string? defaultAuthHeader)
        {
            ArgumentNullException.ThrowIfNull(options);
            ArgumentNullException.ThrowIfNull(defaultEndpoint);
            if (String.IsNullOrWhiteSpace(options.Model)) throw new WaffleConfigurationException("An API subject needs a model name.");
            if (options.TimeoutSeconds < 1 || options.TimeoutSeconds > 3600) throw new WaffleConfigurationException("TimeoutSeconds must be between 1 and 3600; got " + options.TimeoutSeconds + ".");
            if (options.Endpoint != null && !options.Endpoint.IsAbsoluteUri) throw new WaffleConfigurationException("The endpoint must be an absolute URL.");

            _Options = options;
            _Endpoint = options.Endpoint ?? defaultEndpoint;
            _AuthMode = options.AuthMode == AuthModeEnum.Default ? defaultAuth : options.AuthMode;
            _AuthHeader = !String.IsNullOrWhiteSpace(options.AuthHeader) ? options.AuthHeader : (defaultAuthHeader ?? "");
            if (_AuthMode == AuthModeEnum.Header && String.IsNullOrWhiteSpace(_AuthHeader))
                throw new WaffleConfigurationException("Header authentication needs an auth header name.");
            if (String.IsNullOrEmpty(options.ApiKey)) _AuthMode = AuthModeEnum.None;

            _Secrets.Add(options.ApiKey);
            foreach (KeyValuePair<string, string> h in options.Headers) _Secrets.Add(h.Value);

            Info = new SubjectInfo
            {
                Access = AccessKindEnum.Api,
                Provider = provider,
                Endpoint = BaseUrl,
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
                MultiTurn = true,
                SimulatedTools = options.EnableTools,
                SandboxTools = false,
                TokenUsage = true
            };
        }

        /// <inheritdoc />
        public abstract Task<SubjectResponse> SendAsync(SubjectRequest request, CancellationToken token);

        /// <summary>
        /// Dispose the subject. The shared HttpClient stays alive for other subjects.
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
            _Disposed = true;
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
        protected async Task<JsonDocument> PostJsonAsync(string url, string body, Dictionary<string, string>? extraHeaders, CancellationToken token)
        {
            ObjectDisposedException.ThrowIf(_Disposed, this);
            string finalUrl = url;
            if (_AuthMode == AuthModeEnum.Query)
                finalUrl = url + (url.Contains('?', StringComparison.Ordinal) ? "&" : "?") + "key=" + Uri.EscapeDataString(_Options.ApiKey ?? "");

            using (HttpRequestMessage msg = new HttpRequestMessage(HttpMethod.Post, finalUrl))
            using (CancellationTokenSource timeoutCts = new CancellationTokenSource(TimeSpan.FromSeconds(_Options.TimeoutSeconds)))
            using (CancellationTokenSource linked = CancellationTokenSource.CreateLinkedTokenSource(token, timeoutCts.Token))
            {
                msg.Content = new StringContent(body, new UTF8Encoding(false), "application/json");
                ApplyAuth(msg);
                if (extraHeaders != null)
                    foreach (KeyValuePair<string, string> h in extraHeaders) msg.Headers.TryAddWithoutValidation(h.Key, h.Value);
                foreach (KeyValuePair<string, string> h in _Options.Headers) msg.Headers.TryAddWithoutValidation(h.Key, h.Value);

                string text;
                HttpStatusCode status;
                TimeSpan? retryAfter = null;
                try
                {
                    using (HttpResponseMessage resp = await _Http.SendAsync(msg, HttpCompletionOption.ResponseContentRead, linked.Token).ConfigureAwait(false))
                    {
                        status = resp.StatusCode;
                        retryAfter = ReadRetryAfter(resp.Headers.RetryAfter);
                        text = await resp.Content.ReadAsStringAsync(linked.Token).ConfigureAwait(false);
                    }
                }
                catch (OperationCanceledException ex) when (!token.IsCancellationRequested)
                {
                    throw new SubjectException(Info.Provider + " request timed out after " + _Options.TimeoutSeconds + " seconds.", ex, null, true);
                }
                catch (HttpRequestException ex)
                {
                    throw new SubjectException(Info.Provider + " request failed: " + Scrub(ex.Message), ex, null, true);
                }
                catch (IOException ex)
                {
                    throw new SubjectException(Info.Provider + " connection failed: " + Scrub(ex.Message), ex, null, true);
                }
                catch (SocketException ex)
                {
                    throw new SubjectException(Info.Provider + " connection failed: " + Scrub(ex.Message), ex, null, true);
                }

                int code = (int)status;
                if (code < 200 || code > 299)
                {
                    if (ToolsUnsupportedException.Matches(code, text))
                        throw new ToolsUnsupportedException(Info.Provider + " says the model does not support tool calling (HTTP " + code + "): " + ProcessRunner.Excerpt(Scrub(text), 300), code);
                    bool transient = code == 429 || code == 500 || code == 502 || code == 503 || code == 504 || code == 529;
                    throw new SubjectException(Info.Provider + " returned HTTP " + code + ": " + ProcessRunner.Excerpt(Scrub(text), 300), code, transient, retryAfter);
                }

                try
                {
                    JsonDocument doc = JsonDocument.Parse(text);
                    if (doc.RootElement.ValueKind != JsonValueKind.Object)
                    {
                        doc.Dispose();
                        throw new SubjectException(Info.Provider + " returned JSON that is not an object.", code, false);
                    }
                    return doc;
                }
                catch (JsonException ex)
                {
                    throw new SubjectException(Info.Provider + " returned a malformed response: " + ProcessRunner.Excerpt(Scrub(text), 200), ex, code, false);
                }
            }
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
