namespace Waffle.Server.Http
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics;
    using System.IO;
    using System.Linq;
    using System.Text;
    using System.Text.Json;
    using System.Threading;
    using System.Threading.Tasks;
    using SyslogLogging;
    using Waffle.Server.Core;
    using Waffle.Server.Core.Database;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Errors;
    using Waffle.Server.Core.Models;
    using Waffle.Server.Core.Responses;
    using Waffle.Server.Core.Security;
    using Waffle.Server.Core.Services;
    using Waffle.Server.Mcp;
    using WatsonWebserver.Core;

    /// <summary>
    /// Takes every request through the same steps: request id, sign-in, role, tenant, limits, handler, response, error shape
    /// and history.
    /// </summary>
    public sealed class ApiDispatcher
    {
        private const string _InfoKey = "waffle";
        internal const long MaxDiscard = 67108864;
        private const int _MaxRecordedParse = 4194304;
        private readonly ServerServices _Services;
        private readonly CancellationToken _Stopping;
        private int _Active = 0;

        /// <summary>
        /// Requests in progress.
        /// </summary>
        public int Active
        {
            get { return Volatile.Read(ref _Active); }
        }

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="services">Services.</param>
        /// <param name="stopping">Cancelled when the server stops.</param>
        public ApiDispatcher(ServerServices services, CancellationToken stopping)
        {
            _Services = Require.NotNull(services, nameof(services));
            _Stopping = stopping;
        }

        /// <summary>
        /// Set the request id, trace and CORS headers before routing.
        /// </summary>
        /// <param name="http">Watson context.</param>
        public void Prepare(HttpContextBase http)
        {
            Require.NotNull(http, nameof(http));
            string? asked = http.Request.RetrieveHeaderValue("x-request-id");
            bool usable = !String.IsNullOrEmpty(asked) && asked.Length <= 64 && asked.All(c => Char.IsAsciiLetterOrDigit(c) || c == '-' || c == '_' || c == '.');
            RequestInfo info = new RequestInfo
            {
                Method = http.Request.MethodRaw ?? http.Request.Method.ToString(),
                Path = http.Request.Url.RawWithoutQuery,
                SourceIp = Address(http),
                UserAgent = Short(http.Request.Useragent, 256),
                RequestId = usable ? asked : Guid.NewGuid().ToString("N"),
                TraceId = Trace(http)
            };
            http.Metadata = new Dictionary<string, object> { { _InfoKey, info } };
            http.Response.Headers["x-request-id"] = info.RequestId;
            AddCors(http);
        }

        /// <summary>
        /// Answer a CORS preflight.
        /// </summary>
        /// <param name="http">Watson context.</param>
        /// <returns>Task.</returns>
        public async Task PreflightAsync(HttpContextBase http)
        {
            Require.NotNull(http, nameof(http));
            if (http.Response.Headers["x-request-id"] == null) Prepare(http);
            http.Response.Headers["Access-Control-Allow-Methods"] = "GET, POST, PUT, PATCH, DELETE, OPTIONS";
            http.Response.Headers["Access-Control-Allow-Headers"] = "authorization, content-type, x-token, x-access-key, x-secret-key, x-request-id, traceparent, tracestate, idempotency-key, mcp-session-id, mcp-protocol-version, mcp-method, mcp-name, last-event-id";
            http.Response.Headers["Access-Control-Max-Age"] = "600";
            http.Response.StatusCode = 204;
            await http.Response.Send(http.Token).ConfigureAwait(false);
        }

        /// <summary>
        /// Answer a request for a path that has no route.
        /// </summary>
        /// <param name="http">Watson context.</param>
        /// <returns>Task.</returns>
        public Task UnknownAsync(HttpContextBase http)
        {
            Require.NotNull(http, nameof(http));
            return SendErrorAsync(http, Info(http), HasEmptyPart(http) ? EmptyPart() : new ServerException(ErrorCodes.RouteNotFound, "There is no such route."));
        }

        /// <summary>
        /// Answer a failure outside a handler.
        /// </summary>
        /// <param name="http">Watson context.</param>
        /// <param name="exception">Failure.</param>
        /// <returns>Task.</returns>
        public Task FailAsync(HttpContextBase http, Exception exception)
        {
            Require.NotNull(exception, nameof(exception));
            Require.NotNull(http, nameof(http));
            return SendErrorAsync(http, Info(http), Translate(exception, Info(http)));
        }

        /// <summary>
        /// Handle a request.
        /// </summary>
        /// <param name="http">Watson context.</param>
        /// <param name="route">Route.</param>
        /// <param name="handler">Handler.</param>
        /// <returns>Task.</returns>
        public async Task HandleAsync(HttpContextBase http, ApiRoute route, Func<ApiCall, Task<object?>> handler)
        {
            Require.NotNull(http, nameof(http));
            Require.NotNull(route, nameof(route));
            Require.NotNull(handler, nameof(handler));
            Stopwatch watch = Stopwatch.StartNew();
            DateTime started = Require.Now();
            RequestInfo info = Info(http);
            info = new RequestInfo { Method = route.Method, Path = route.Path, SourceIp = info.SourceIp, UserAgent = info.UserAgent, RequestId = info.RequestId, TraceId = info.TraceId };
            Caller? caller = null;
            byte[] body = Array.Empty<byte>();
            string? sent = null;
            long sentBytes = 0;
            Interlocked.Increment(ref _Active);
            using CancellationTokenSource source = CancellationTokenSource.CreateLinkedTokenSource(http.Token, _Stopping);
            try
            {
                // The router ignores empty parts, so a client that forgot an id would get the answer of another route.
                if (HasEmptyPart(http)) throw EmptyPart();
                if (_Services.IsStopping && route.Role != null) throw new ServerException(ErrorCodes.ShuttingDown, "The server is stopping.", null, 5);
                Dictionary<string, string> query = QueryBinder.Parse(http.Request.Query.Querystring);
                if (route.Role != null) caller = await AuthorizeAsync(http, route, info, query, source.Token).ConfigureAwait(false);
                body = await ReadBodyAsync(http, route, source.Token).ConfigureAwait(false);
                object? result = await handler(new ApiCall(route, http, info, caller, query, body, source.Token)).ConfigureAwait(false);
                if (result is ApiContent content)
                {
                    sentBytes = content.Length;
                    await SendContentAsync(http, route, content, source.Token).ConfigureAwait(false);
                }
                else if (result is McpReply reply)
                {
                    // Its body can hold captured content, so the request history keeps only the size.
                    sentBytes = reply.Body.LongLength;
                    await SendReplyAsync(http, reply, source.Token).ConfigureAwait(false);
                }
                else
                {
                    int status = result is ApiStatus other ? other.Status : route.Status;
                    object? value = result is ApiStatus wrapped ? wrapped.Body : result;
                    http.Response.StatusCode = status;
                    if (value == null)
                    {
                        await http.Response.Send(source.Token).ConfigureAwait(false);
                    }
                    else
                    {
                        sent = JsonSerializer.Serialize(value, value.GetType(), ServerJson.Options);
                        sentBytes = await SendJsonAsync(http, sent, source.Token).ConfigureAwait(false);
                    }
                }
            }
            catch (OperationCanceledException) when (http.Token.IsCancellationRequested || http.RequestAborted)
            {
                // The client went away. There is nobody to answer.
                http.Response.StatusCode = 499;
            }
            catch (Exception e)
            {
                ServerException error = Translate(e, info);
                // Before the answer, so whoever gets the answer finds the event in the audit log.
                if (caller != null && error.Status == 403) await _Services.Audit.RecordAsync(caller, "accessDenied", null, null, null, error.Code, "denied").ConfigureAwait(false);
                sent = await SendErrorAsync(http, info, error, caller?.User.Id).ConfigureAwait(false);
                sentBytes = sent.Length;
            }
            finally
            {
                Interlocked.Decrement(ref _Active);
            }
            _Services.Metrics.Request(route.Method, route.Path, http.Response.StatusCode, watch.Elapsed.TotalSeconds);
            if (route.Path.StartsWith("/api/", StringComparison.Ordinal) || route.Path == McpEndpoint.Path) Record(http, route, info, caller, started, watch.Elapsed.TotalMilliseconds, body, sent, sentBytes);
        }

        internal static RequestInfo Info(HttpContextBase http)
        {
            return http.Metadata is Dictionary<string, object> data && data.TryGetValue(_InfoKey, out object? info) ? (RequestInfo)info : new RequestInfo { RequestId = Guid.NewGuid().ToString("N") };
        }

        /// <summary>
        /// Whether a browser origin is this server itself.
        /// </summary>
        /// <param name="origin">Value of the header.</param>
        /// <param name="http">Request.</param>
        /// <returns>True when host and port are the same.</returns>
        internal static bool IsSameHost(string origin, HttpContextBase http)
        {
            string? host = http.Request.RetrieveHeaderValue("host");
            return host != null && Uri.TryCreate(origin, UriKind.Absolute, out Uri? uri) && String.Equals(uri.Authority, host, StringComparison.OrdinalIgnoreCase);
        }

        private static string? Short(string? value, int max)
        {
            return value != null && value.Length > max ? value.Substring(0, max) : value;
        }

        private static string Trace(HttpContextBase http)
        {
            string? parent = http.Request.RetrieveHeaderValue("traceparent");
            if (parent != null && ActivityContext.TryParse(parent, null, out ActivityContext context)) return context.TraceId.ToString();
            return Activity.Current?.TraceId.ToString() ?? ActivityTraceId.CreateRandom().ToString();
        }

        private string Address(HttpContextBase http)
        {
            string direct = http.Request.Source.IpAddress;
            List<string> trusted = _Services.Settings.Current.Rest.TrustedProxies;
            string? forwarded = trusted.Contains(direct, StringComparer.Ordinal) ? http.Request.RetrieveHeaderValue("x-forwarded-for") : null;
            if (String.IsNullOrEmpty(forwarded)) return direct;
            // The nearest address that is not one of our proxies. Entries before it may be invented by the client.
            string? found = forwarded.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).LastOrDefault(a => !trusted.Contains(a, StringComparer.Ordinal));
            return found != null && System.Net.IPAddress.TryParse(found, out System.Net.IPAddress? address) ? address.ToString() : direct;
        }

        private void AddCors(HttpContextBase http)
        {
            string? origin = http.Request.RetrieveHeaderValue("origin");
            if (String.IsNullOrEmpty(origin) || !_Services.IsOriginAllowed(origin)) return;
            http.Response.Headers["Access-Control-Allow-Origin"] = origin;
            http.Response.Headers["Vary"] = "Origin";
            http.Response.Headers["Access-Control-Expose-Headers"] = "x-request-id, retry-after, x-total-bytes, content-disposition, mcp-session-id";
        }

        private async Task<Caller> AuthorizeAsync(HttpContextBase http, ApiRoute route, RequestInfo info, Dictionary<string, string> query, CancellationToken token)
        {
            Caller? caller = await _Services.Auth.AuthenticateAsync(http.Request.RetrieveHeaderValue, info, token).ConfigureAwait(false);
            if (caller == null) throw new ServerException(ErrorCodes.NotAuthenticated, "Sign in first.");
            if (!caller.Allows(route.Role!.Value))
            {
                await _Services.Audit.RecordAsync(caller, "accessDenied", null, null, null, "needs " + ServerJson.EnumText(route.Role.Value), "denied", token: token).ConfigureAwait(false);
                throw new ServerException(ErrorCodes.AccessDenied, "This needs the role " + ServerJson.EnumText(route.Role.Value) + ".").With("requiredRole", ServerJson.EnumText(route.Role.Value));
            }
            if (!query.TryGetValue(QueryBinder.TenantParameter, out string? tenantId) || tenantId.Length < 1) return caller;
            Caller limited = caller.InTenant(tenantId);
            if (caller.IsSystemAdministrator && await _Services.Database.Tenants.ReadAsync(TenantScope.All, tenantId, token).ConfigureAwait(false) == null) throw new ServerException(ErrorCodes.TenantNotFound, "No such tenant.");
            return limited;
        }

        private async Task<byte[]> ReadBodyAsync(HttpContextBase http, ApiRoute route, CancellationToken token)
        {
            if (route.BodyType == null && route.BodyMediaType == null) return Array.Empty<byte>();
            long limit = route.BodyMediaType != null ? _Services.Settings.Current.Rest.MaxUploadBytes : _Services.Settings.Current.Rest.MaxBodyBytes;
            ServerException tooLarge = new ServerException(ErrorCodes.TooLarge, "The body is larger than " + limit + " bytes.").With("limitBytes", limit.ToString(System.Globalization.CultureInfo.InvariantCulture));
            if (http.Request.ContentLength > limit)
            {
                await DiscardAsync(http, token).ConfigureAwait(false);
                throw tooLarge;
            }
            byte[] body = await http.Request.ReadBodyAsync(token).ConfigureAwait(false) ?? Array.Empty<byte>();
            return body.LongLength > limit ? throw tooLarge : body;
        }

        private static async Task DiscardAsync(HttpContextBase http, CancellationToken token)
        {
            // Most clients read the answer only after they sent the whole body, so a moderate excess is read and dropped.
            if (http.Request.ContentLength > MaxDiscard || http.Request.Data == null) return;
            byte[] buffer = new byte[65536];
            long left = http.Request.ContentLength;
            while (left > 0)
            {
                int count = await http.Request.Data.ReadAsync(buffer.AsMemory(0, (int)Math.Min(buffer.Length, left)), token).ConfigureAwait(false);
                if (count < 1) return;
                left -= count;
            }
        }

        internal ServerException Translate(Exception exception, RequestInfo info)
        {
            if (exception is AggregateException aggregate && aggregate.InnerException != null) exception = aggregate.InnerException;
            if (exception is ServerException known) return known;
            if (exception is FieldException field) return ServerException.Invalid(JsonNamingPolicy.CamelCase.ConvertName(field.Field), field.Code, field.Message);
            if (exception is OperationCanceledException && _Stopping.IsCancellationRequested) return new ServerException(ErrorCodes.ShuttingDown, "The server is stopping.", null, 5);
            _Services.Logging.Error("[Http] " + LogText.Word(info.Method) + " " + LogText.Line(info.Path) + " failed, request " + LogText.Word(info.RequestId) + ": " + exception);
            return new ServerException(ErrorCodes.InternalError, "Something went wrong. The log has details under this request id.", null, null, exception);
        }

        /// <summary>
        /// Write an answer with an error to the log, so that its request id can be found there.
        /// </summary>
        /// <param name="info">Request.</param>
        /// <param name="error">Error.</param>
        /// <param name="userId">Caller, when it is known.</param>
        internal void LogRefusal(RequestInfo info, ServerException error, string? userId)
        {
            Require.NotNull(info, nameof(info));
            Require.NotNull(error, nameof(error));
            // It is in the log already, with its cause.
            if (error.Code == ErrorCodes.InternalError) return;
            Severity severity = error.Code == ErrorCodes.DatabaseUnavailable ? Severity.Error : error.Status == 502 ? Severity.Warn : Severity.Debug;
            if (severity < _Services.Logging.Settings.MinimumSeverity) return;
            string cause = error.InnerException == null || severity == Severity.Debug ? "" : ": " + LogText.Line(error.InnerException.Message);
            _Services.Logging.Log(severity, "[Http] " + LogText.Word(info.Method) + " " + LogText.Line(info.Path) + " answered " + error.Status.ToString(System.Globalization.CultureInfo.InvariantCulture) + " " + LogText.Word(error.Code)
                + (error.Fields.Count < 1 ? "" : " fields=" + LogText.Quote(String.Join(",", error.Fields.Take(10).Select(f => f.Field)))) + " user=" + LogText.Word(userId) + " address=" + LogText.Word(info.SourceIp) + " request=" + LogText.Word(info.RequestId) + cause);
        }

        private async Task<string> SendErrorAsync(HttpContextBase http, RequestInfo info, ServerException error, string? userId = null)
        {
            LogRefusal(info, error, userId);
            ErrorResponse body = new ErrorResponse { Code = error.Code, Message = error.Message, Parameters = error.Parameters, Fields = error.Fields.Take(100).ToList(), RequestId = info.RequestId, TraceId = info.TraceId };
            string json = ServerJson.Serialize(body);
            if (http.Response.ResponseStarted || http.Response.ResponseSent) return json;
            http.Response.StatusCode = error.Status;
            if (error.RetryAfterSeconds != null) http.Response.Headers["Retry-After"] = error.RetryAfterSeconds.Value.ToString(System.Globalization.CultureInfo.InvariantCulture);
            if (error.Status == 401) http.Response.Headers["WWW-Authenticate"] = "Bearer";
            try
            {
                await SendJsonAsync(http, json, CancellationToken.None).ConfigureAwait(false);
            }
            catch (IOException)
            {
                // The client is gone.
            }
            return json;
        }

        private static async Task<long> SendJsonAsync(HttpContextBase http, string json, CancellationToken token)
        {
            http.Response.ContentType = "application/json; charset=utf-8";
            http.Response.Headers["Cache-Control"] = "no-store";
            byte[] bytes = Encoding.UTF8.GetBytes(json);
            await http.Response.Send(bytes, token).ConfigureAwait(false);
            return bytes.LongLength;
        }

        private static bool HasEmptyPart(HttpContextBase http)
        {
            string path = http.Request.Url.RawWithoutQuery ?? "";
            if (!path.StartsWith("/api/", StringComparison.OrdinalIgnoreCase)) return false;
            foreach (string part in path.Substring(1).Split('/')) if (String.IsNullOrWhiteSpace(Uri.UnescapeDataString(part))) return true;
            return false;
        }

        private static ServerException EmptyPart()
        {
            return ServerException.Invalid("id", "required", "A part of the path is empty. An id is missing, or there is a slash too many.");
        }

        private static async Task SendContentAsync(HttpContextBase http, ApiRoute route, ApiContent content, CancellationToken token)
        {
            using (content.Body)
            {
                http.Response.StatusCode = route.Status;
                http.Response.ContentType = content.ContentType;
                http.Response.Headers["Cache-Control"] = "no-store";
                foreach (KeyValuePair<string, string> header in content.Headers) http.Response.Headers[header.Key] = header.Value;
                if (content.Length < 1) await http.Response.Send(token).ConfigureAwait(false);
                else await http.Response.Send(content.Length, content.Body, token).ConfigureAwait(false);
            }
        }

        private static async Task SendReplyAsync(HttpContextBase http, McpReply reply, CancellationToken token)
        {
            http.Response.StatusCode = reply.Status;
            http.Response.Headers["Cache-Control"] = "no-store";
            foreach (KeyValuePair<string, string> header in reply.Headers) http.Response.Headers[header.Key] = header.Value;
            if (reply.ContentType != null) http.Response.ContentType = reply.ContentType;
            if (reply.Body.Length < 1) await http.Response.Send(token).ConfigureAwait(false);
            else await http.Response.Send(reply.Body, token).ConfigureAwait(false);
        }

        private void Record(HttpContextBase http, ApiRoute route, RequestInfo info, Caller? caller, DateTime started, double durationMs, byte[] body, string? sent, long sentBytes)
        {
            if (!_Services.Settings.Current.RequestHistory.Enabled) return;
            int max = _Services.Settings.Current.RequestHistory.MaxBodyBytes;
            RequestHistoryEntry entry = new RequestHistoryEntry
            {
                TenantId = caller?.Tenant.Id,
                UserId = caller?.User.Id,
                CredentialId = caller?.Credential?.Id,
                Principal = caller?.Principal,
                Method = route.Method,
                Path = route.Path,
                Url = Redactor.Url(http.Request.Url.RawWithQuery ?? route.Path),
                StatusCode = http.Response.StatusCode,
                DurationMs = Math.Round(durationMs, 3),
                SourceIp = info.SourceIp,
                RequestId = info.RequestId,
                TraceId = info.TraceId,
                RequestHeaders = Redactor.Headers(Pairs(http.Request.Headers)),
                ResponseHeaders = Redactor.Headers(Pairs(http.Response.Headers)),
                RequestBodyBytes = body.LongLength,
                ResponseBodyBytes = sentBytes,
                CreatedUtc = started,
                CompletedUtc = Require.Now()
            };
            if (max > 0)
            {
                string? request = body.Length < 1 ? null : route.BodyMediaType != null ? "[" + route.BodyMediaType + "]" : body.Length > _MaxRecordedParse ? "[too large]" : Redactor.Body(Encoding.UTF8.GetString(body));
                string? response = sent == null ? null : sent.Length > _MaxRecordedParse ? "[too large]" : Redactor.Body(sent);
                entry.RequestBodyTruncated = request != null && (request.Length > max || body.Length > _MaxRecordedParse);
                entry.ResponseBodyTruncated = response != null && (response.Length > max || sent!.Length > _MaxRecordedParse);
                entry.RequestBody = Short(request, max);
                entry.ResponseBody = Short(response, max);
            }
            _Services.History.Enqueue(entry);
        }

        private static IEnumerable<KeyValuePair<string, string>> Pairs(System.Collections.Specialized.NameValueCollection? headers)
        {
            if (headers == null) yield break;
            foreach (string? name in headers.AllKeys) if (name != null) yield return new KeyValuePair<string, string>(name, headers[name] ?? "");
        }
    }
}
