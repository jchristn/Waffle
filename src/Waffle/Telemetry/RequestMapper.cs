namespace Waffle.Telemetry
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;
    using Waffle.Cases;
    using Waffle.Exceptions;
    using Waffle.Execution;
    using Waffle.Hosting;
    using Waffle.Subjects;
    using Waffle.Subjects.ToolLoop;

    /// <summary>
    /// Fills request, attempt and tool call records from what subjects and the tool loop return. Thread safe (stateless).
    /// </summary>
    public static class RequestMapper
    {
        private static readonly HashSet<string> _Headers = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "content-type", "content-encoding", "server", "date", "via", "cf-ray", "retry-after", "server-timing", "openai-processing-ms", "openai-version",
            "request-id", "x-request-id", "x-goog-request-id", "x-amzn-requestid", "apim-request-id", "x-generation-id"
        };

        /// <summary>
        /// A request record from a request.
        /// </summary>
        /// <param name="request">Request. Not null.</param>
        /// <param name="info">Subject it goes to. Not null.</param>
        /// <param name="purpose">Why it is sent.</param>
        /// <returns>Record.</returns>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        /// <exception cref="ArgumentOutOfRangeException">Unknown purpose.</exception>
        public static RequestTelemetry From(SubjectRequest request, SubjectInfo info, RequestPurposeEnum purpose)
        {
            ArgumentNullException.ThrowIfNull(request);
            Guard.Defined(purpose, nameof(purpose));
            RequestTelemetry r = Start(info, purpose);
            Sampling(r, request.Sampling);
            r.ToolDefinitions = request.Tools.Count;
            r.ToolDefinitionBytes = request.Tools.Sum(t => Bytes(t.Name) + Bytes(t.Description) + Bytes(t.ParametersSchemaJson));
            r.Messages = request.Messages.Count;
            r.EstimatedInputTokens = RequestGateway.EstimateTokens(request);
            r.StreamingMode = request.Streaming;
            r.AttemptTimeoutSeconds = request.AttemptTimeoutSeconds;
            r.FirstOutputTimeoutSeconds = request.FirstOutputTimeoutSeconds;
            r.IdleTimeoutSeconds = request.IdleTimeoutSeconds;
            Unset(r, r.AttemptTimeoutSeconds, "attemptTimeoutSeconds");
            Unset(r, r.FirstOutputTimeoutSeconds, "firstOutputTimeoutSeconds");
            Unset(r, r.IdleTimeoutSeconds, "idleTimeoutSeconds");
            return r;
        }

        /// <summary>
        /// A request record from a harness episode.
        /// </summary>
        /// <param name="request">Episode. Not null.</param>
        /// <param name="info">Subject. Not null.</param>
        /// <returns>Record.</returns>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        public static RequestTelemetry From(EpisodeRequest request, SubjectInfo info)
        {
            ArgumentNullException.ThrowIfNull(request);
            RequestTelemetry r = Start(info, RequestPurposeEnum.Subject);
            Sampling(r, request.Sampling);
            r.Messages = 1;
            r.EstimatedInputTokens = RequestGateway.EstimateTokens(request.Prompt) + RequestGateway.EstimateTokens(request.System);
            r.SetMissing(TelemetryMissingEnum.NotApplicable, "toolDefinitions", "toolDefinitionBytes", "streamingMode", "attemptTimeoutSeconds", "firstOutputTimeoutSeconds", "idleTimeoutSeconds", "requestBody");
            return r;
        }

        /// <summary>
        /// Fill in the outcome and measurements of an attempt that worked. The response's reasoning is included.
        /// </summary>
        /// <param name="attempt">Record. Not null.</param>
        /// <param name="response">Response. Not null.</param>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        public static void Succeeded(AttemptTelemetry attempt, SubjectResponse response)
        {
            ArgumentNullException.ThrowIfNull(attempt);
            ArgumentNullException.ThrowIfNull(response);
            Measured(attempt, response.Exchange);
            Usage(attempt, response.Usage, TelemetryMissingEnum.NotReportedByProvider);
            attempt.ServedModel = response.ServedModel;
            attempt.FinishReason = response.FinishReason;
            attempt.MalformedToolCalls = response.MalformedToolCalls;
            attempt.Reasoning = response.Reasoning;
            attempt.RetryDecision = TelemetryRetryEnum.None;
            if (response.ServedModel == null) attempt.SetMissing(TelemetryMissingEnum.NotReportedByProvider, "servedModel");
            if (response.FinishReason == null) attempt.SetMissing(TelemetryMissingEnum.NotReportedByProvider, "finishReason");
            if (response.Reasoning == null) attempt.SetMissing(TelemetryMissingEnum.NotInResponse, "reasoning");
            attempt.SetMissing(TelemetryMissingEnum.NotApplicable, "errorClass", "error", "transient", "retryDelayMs", "retryAfterMs");
        }

        /// <summary>
        /// Fill in the outcome and measurements of an attempt that failed.
        /// </summary>
        /// <param name="attempt">Record. Not null.</param>
        /// <param name="exception">Failure. Not null.</param>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        public static void Failed(AttemptTelemetry attempt, SubjectException exception)
        {
            ArgumentNullException.ThrowIfNull(attempt);
            ArgumentNullException.ThrowIfNull(exception);
            // A harness gives its exit code in the same place.
            bool episode = attempt.Missing != null && attempt.Missing.TryGetValue("statusCode", out TelemetryMissingEnum why) && why == TelemetryMissingEnum.NotApplicable;
            Measured(attempt, exception.Exchange);
            if (attempt.StatusCode == null && !episode && exception.StatusCode >= 100 && exception.StatusCode <= 999) attempt.StatusCode = exception.StatusCode;
            attempt.ErrorClass = exception.Failure;
            attempt.Error = exception.Message;
            attempt.Transient = exception.IsTransient;
            attempt.RetryAfterMs = exception.RetryAfter?.TotalMilliseconds;
            if (attempt.RetryAfterMs == null) attempt.SetMissing(TelemetryMissingEnum.NotReportedByProvider, "retryAfterMs");
            attempt.SetMissing(TelemetryMissingEnum.NoResponse, "servedModel", "finishReason", "malformedToolCalls", "reasoning",
                "inputTokens", "outputTokens", "cachedInputTokens", "cacheWriteTokens", "reasoningTokens", "totalTokens");
            if (attempt.RetryDecision == null) attempt.RetryDecision = exception.IsTransient ? TelemetryRetryEnum.Exhausted : TelemetryRetryEnum.NotRetryable;
            if (attempt.RetryDelayMs == null) attempt.SetMissing(TelemetryMissingEnum.NotApplicable, "retryDelayMs");
        }

        /// <summary>
        /// Fill in the result of an attempt that was a harness episode. Timing and usage of single requests inside it are
        /// known to the harness only.
        /// </summary>
        /// <param name="attempt">Record. Not null.</param>
        /// <param name="result">Result. Not null.</param>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        public static void EpisodeSucceeded(AttemptTelemetry attempt, EpisodeResult result)
        {
            ArgumentNullException.ThrowIfNull(attempt);
            ArgumentNullException.ThrowIfNull(result);
            Measured(attempt, null);
            Usage(attempt, result.Usage, TelemetryMissingEnum.NotReportedByHarness);
            attempt.ServedModel = result.ServedModel;
            attempt.RetryDecision = TelemetryRetryEnum.None;
            if (result.ServedModel == null) attempt.SetMissing(TelemetryMissingEnum.NotReportedByHarness, "servedModel");
            attempt.SetMissing(TelemetryMissingEnum.NotApplicable, "finishReason", "malformedToolCalls", "reasoning", "errorClass", "error", "transient", "retryDelayMs", "retryAfterMs");
        }

        /// <summary>
        /// Fill in an attempt that was stopped before it ended.
        /// </summary>
        /// <param name="attempt">Record. Not null.</param>
        /// <param name="reason">Why, or null.</param>
        /// <exception cref="ArgumentNullException">Attempt is null.</exception>
        public static void Canceled(AttemptTelemetry attempt, string? reason)
        {
            ArgumentNullException.ThrowIfNull(attempt);
            Measured(attempt, null);
            attempt.Error = reason;
            attempt.RetryDecision = TelemetryRetryEnum.Canceled;
            attempt.SetMissing(TelemetryMissingEnum.NoResponse, "servedModel", "finishReason", "malformedToolCalls", "reasoning", "inputTokens", "outputTokens", "cachedInputTokens", "cacheWriteTokens", "reasoningTokens",
                "totalTokens", "costUsd", "outputTokensPerSecond", "endToEndTokensPerSecond");
            attempt.SetMissing(TelemetryMissingEnum.NotApplicable, "errorClass", "transient", "retryDelayMs", "retryAfterMs");
        }

        /// <summary>
        /// Say that a failed attempt is repeated.
        /// </summary>
        /// <param name="attempt">Record. Not null.</param>
        /// <param name="delay">Wait before the next attempt. Below zero counts as zero.</param>
        /// <exception cref="ArgumentNullException">Attempt is null.</exception>
        public static void Retried(AttemptTelemetry attempt, TimeSpan delay)
        {
            ArgumentNullException.ThrowIfNull(attempt);
            attempt.RetryDecision = TelemetryRetryEnum.Retried;
            attempt.RetryDelayMs = Guard.AtLeastZero(delay).TotalMilliseconds;
        }

        /// <summary>
        /// Use estimated token counts, for a provider or harness that did not report any.
        /// </summary>
        /// <param name="record">Record. Not null.</param>
        /// <param name="input">Input tokens. Below zero counts as zero.</param>
        /// <param name="output">Output tokens. Below zero counts as zero.</param>
        /// <exception cref="ArgumentNullException">Record is null.</exception>
        public static void Estimated(TelemetryUsage record, long input, long output)
        {
            ArgumentNullException.ThrowIfNull(record);
            record.InputTokens = Guard.AtLeastZero(input);
            record.OutputTokens = Guard.AtLeastZero(output);
            record.SetOrigin(TelemetryOriginEnum.Estimated, "inputTokens", "outputTokens");
        }

        /// <summary>
        /// Copy reported token counts.
        /// </summary>
        /// <param name="record">Record. Not null.</param>
        /// <param name="usage">Counts, or null when none were reported.</param>
        /// <param name="missing">Reason given for counts that were not reported.</param>
        /// <exception cref="ArgumentNullException">Record is null.</exception>
        public static void Usage(TelemetryUsage record, TokenUsage? usage, TelemetryMissingEnum missing)
        {
            ArgumentNullException.ThrowIfNull(record);
            Guard.Defined(missing, nameof(missing));
            record.InputTokens = usage?.InputTokens;
            record.OutputTokens = usage?.OutputTokens;
            record.CachedInputTokens = usage?.CachedInputTokens;
            record.CacheWriteTokens = usage?.CacheWriteTokens;
            record.ReasoningTokens = usage?.ReasoningTokens;
            if (usage == null) record.SetMissing(missing, "inputTokens", "outputTokens", "totalTokens");
            if (record.CachedInputTokens == null) record.SetMissing(missing, "cachedInputTokens");
            if (record.CacheWriteTokens == null) record.SetMissing(missing, "cacheWriteTokens");
            if (record.ReasoningTokens == null) record.SetMissing(missing, "reasoningTokens");
        }

        /// <summary>
        /// Copy every measurement of an exchange, and say why the others are missing.
        /// </summary>
        /// <param name="a">Record. Not null.</param>
        /// <param name="exchange">Measurements, or null when the subject does not measure.</param>
        /// <exception cref="ArgumentNullException">Record is null.</exception>
        public static void Measured(AttemptTelemetry a, SubjectExchange? exchange)
        {
            ArgumentNullException.ThrowIfNull(a);
            if (exchange == null)
            {
                a.SetMissing(TelemetryMissingEnum.NotMeasuredBySubject, "sentUtc", "endpointHost", "connectionReused", "dnsMs", "connectMs", "tlsMs", "headersMs", "firstByteMs", "firstReasoningMs", "firstTextMs",
                    "firstToolCallMs", "firstOutputMs", "lastOutputMs", "totalMs", "gapMedianMs", "gapP95Ms", "gapMaxMs", "chunks", "requestBytes", "responseBytes", "httpVersion", "statusCode", "streamRequested", "streamed",
                    "streamRefused", "responseHeaders", "rateLimitHeaders", "providerRequestId", "parts", "requestBody", "responseBody");
                return;
            }
            a.SentUtc = exchange.StartedUtc;
            a.EndpointHost = exchange.Host;
            a.ConnectionReused = exchange.ConnectionOpened == null ? null : !exchange.ConnectionOpened;
            a.DnsMs = exchange.DnsMs;
            a.ConnectMs = exchange.ConnectMs;
            a.TlsMs = exchange.TlsMs;
            a.HeadersMs = exchange.HeadersMs;
            a.FirstByteMs = exchange.FirstByteMs;
            a.FirstReasoningMs = exchange.FirstReasoningMs;
            a.FirstTextMs = exchange.FirstTextMs;
            a.FirstToolCallMs = exchange.FirstToolCallMs;
            a.FirstOutputMs = exchange.FirstOutputMs;
            a.LastOutputMs = exchange.LastOutputMs;
            a.TotalMs = exchange.TotalMs;
            a.GapMedianMs = exchange.GapMedianMs;
            a.GapP95Ms = exchange.GapP95Ms;
            a.GapMaxMs = exchange.GapMaxMs;
            a.Chunks = exchange.Streamed ? exchange.OutputParts : null;
            a.RequestBytes = exchange.RequestBytes;
            a.ResponseBytes = exchange.ResponseBytes;
            a.HttpVersion = exchange.HttpVersion;
            a.StatusCode = exchange.StatusCode;
            a.StreamRequested = exchange.StreamRequested;
            a.Streamed = exchange.Streamed;
            a.StreamRefused = exchange.StreamRefused;
            a.ProviderRequestId = exchange.ProviderRequestId;
            a.Parts = exchange.Parts == null || (!exchange.Streamed && exchange.Parts.Count == 0) ? null : new List<StreamPart>(exchange.Parts);
            a.RequestBody = exchange.RequestBody;
            a.ResponseBody = exchange.ResponseBody;

            // The list is checked again here because a host's own subject may have kept every header.
            Dictionary<string, string> kept = exchange.ResponseHeaders.Where(h => _Headers.Contains(h.Key)).ToDictionary(h => h.Key.ToLowerInvariant(), h => h.Value, StringComparer.Ordinal);
            Dictionary<string, string> limits = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (KeyValuePair<string, string> h in exchange.ResponseHeaders)
                if (h.Key.Contains("ratelimit", StringComparison.OrdinalIgnoreCase)) limits[h.Key.ToLowerInvariant()] = h.Value;
            a.ResponseHeaders = kept.Count > 0 ? kept : null;
            a.RateLimitHeaders = limits.Count > 0 ? limits : null;

            TelemetryMissingEnum response = exchange.StatusCode == null ? TelemetryMissingEnum.NoResponse : TelemetryMissingEnum.NotReportedByProvider;
            TelemetryMissingEnum connection = exchange.ConnectionOpened == null ? TelemetryMissingEnum.NotReportedByTransport : exchange.ConnectionOpened == false ? TelemetryMissingEnum.ConnectionReused : TelemetryMissingEnum.NotApplicable;
            a.SetMissing(connection, "connectionReused", "dnsMs", "connectMs", "tlsMs");
            a.SetMissing(response, "statusCode", "httpVersion", "responseHeaders", "rateLimitHeaders", "providerRequestId", "headersMs", "firstByteMs");
            a.SetMissing(exchange.Streamed ? TelemetryMissingEnum.NotInResponse : exchange.StatusCode == null ? TelemetryMissingEnum.NoResponse : TelemetryMissingEnum.EndpointDidNotStream,
                "firstReasoningMs", "firstTextMs", "firstToolCallMs", "firstOutputMs", "lastOutputMs", "gapMedianMs", "gapP95Ms", "gapMaxMs", "chunks");
            a.SetMissing(exchange.Streamed ? TelemetryMissingEnum.CaptureDisabled : TelemetryMissingEnum.EndpointDidNotStream, "parts");
            a.SetMissing(TelemetryMissingEnum.CaptureDisabled, "requestBody", "responseBody");
            a.SetMissing(TelemetryMissingEnum.NotRecorded, "endpointHost");
        }

        /// <summary>
        /// A tool call record from a call and its result.
        /// </summary>
        /// <param name="call">Call. Not null.</param>
        /// <param name="result">Result. Not null.</param>
        /// <param name="step">Zero-based round of tool calls. Below zero counts as zero.</param>
        /// <param name="durationMs">Duration in milliseconds.</param>
        /// <returns>Record, ready to write.</returns>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        public static ToolCallTelemetry From(ToolCall call, ToolExecutionResult result, int step, double durationMs)
        {
            ArgumentNullException.ThrowIfNull(call);
            ArgumentNullException.ThrowIfNull(result);
            ToolCallTelemetry t = ToolCall(call.Id, call.Name, call.ArgumentsJson, result.Result, Guard.AtLeastZero(step), result.IsError, result.Malformed, result.ExitCode, Guard.AtLeastZero(durationMs));
            t.ArgumentParseMs = result.ArgumentParseMs;
            return t;
        }

        /// <summary>
        /// A tool call record from a call that was reconstructed after a harness episode. It has no duration.
        /// </summary>
        /// <param name="call">Call. Not null.</param>
        /// <returns>Record, ready to write.</returns>
        /// <exception cref="ArgumentNullException">Call is null.</exception>
        public static ToolCallTelemetry From(ToolCallRecord call)
        {
            ArgumentNullException.ThrowIfNull(call);
            ToolCallTelemetry t = ToolCall(null, call.Name, call.ArgumentsJson, call.Result, call.Step, call.IsError, call.Malformed, call.ExitCode, null);
            t.SetMissing(TelemetryMissingEnum.NotReportedByHarness, "callId", "argumentParseMs", "durationMs");
            return t;
        }

        /// <summary>
        /// A harness record from an episode.
        /// </summary>
        /// <param name="info">Subject. Not null.</param>
        /// <param name="request">Episode. Not null.</param>
        /// <returns>Record.</returns>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        public static HarnessTelemetry Harness(SubjectInfo info, EpisodeRequest request)
        {
            ArgumentNullException.ThrowIfNull(info);
            ArgumentNullException.ThrowIfNull(request);
            HarnessTelemetry h = new HarnessTelemetry { Adapter = info.Harness, Version = info.HarnessVersion, Resumed = request.Resume, Prompt = request.Prompt };
            h.SetMissing(TelemetryMissingEnum.NotReportedByHarness, "version", "sessionId", "servedModel", "reportedTurns", "reportedToolCalls", "inputTokens", "outputTokens", "cachedInputTokens", "cacheWriteTokens",
                "reasoningTokens", "totalTokens", "costUsd");
            h.SetMissing(TelemetryMissingEnum.NotApplicable, "inputPricePerMillion", "outputPricePerMillion");
            h.SetOrigin(TelemetryOriginEnum.Reported, "costUsd");
            return h;
        }

        /// <summary>
        /// Fill in the result of a harness episode.
        /// </summary>
        /// <param name="harness">Record. Not null.</param>
        /// <param name="result">Result. Not null.</param>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        public static void Succeeded(HarnessTelemetry harness, EpisodeResult result)
        {
            ArgumentNullException.ThrowIfNull(harness);
            ArgumentNullException.ThrowIfNull(result);
            Usage(harness, result.Usage, TelemetryMissingEnum.NotReportedByHarness);
            harness.ServedModel = result.ServedModel;
            harness.SessionId ??= result.SessionId;
            harness.ReportedTurns ??= result.Turns;
            harness.ReportedToolCalls ??= result.ToolCalls;
            harness.CostUsd = result.CostUsd;
            harness.ExitCode = result.ExitCode;
            harness.TimedOut = false;
            harness.FinalMessage = result.FinalMessage;
            harness.Stderr ??= result.StandardError;
            harness.SetMissing(TelemetryMissingEnum.NotApplicable, "error");
        }

        /// <summary>
        /// Fill in what is known of a harness episode that failed.
        /// </summary>
        /// <param name="harness">Record. Not null.</param>
        /// <param name="exception">Failure. Not null.</param>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        public static void Failed(HarnessTelemetry harness, Exception exception)
        {
            ArgumentNullException.ThrowIfNull(harness);
            ArgumentNullException.ThrowIfNull(exception);
            harness.TimedOut = TelemetryScope.StatusOf(exception) == TelemetryStatusEnum.TimedOut;
            harness.ExitCode ??= (exception as SubjectException)?.StatusCode;
            if (harness.ExitCode == null) harness.SetMissing(TelemetryMissingEnum.NoResponse, "exitCode");
            harness.SetMissing(TelemetryMissingEnum.NoResponse, "finalMessage");
            if (harness.Stderr == null) harness.SetMissing(TelemetryMissingEnum.NoResponse, "stderr");
        }

        internal static long Bytes(string? text)
        {
            return String.IsNullOrEmpty(text) ? 0 : Encoding.UTF8.GetByteCount(text);
        }

        private static RequestTelemetry Start(SubjectInfo info, RequestPurposeEnum purpose)
        {
            ArgumentNullException.ThrowIfNull(info);
            Uri? uri;
            string? host = Uri.TryCreate(info.Endpoint, UriKind.Absolute, out uri) ? uri.Authority : null;
            RequestTelemetry r = new RequestTelemetry { Purpose = purpose, Provider = info.Provider ?? info.Harness ?? info.Access.ToString().ToLowerInvariant(), RequestedModel = info.Model, EndpointHost = host };
            if (host == null) r.SetMissing(TelemetryMissingEnum.NotApplicable, "endpointHost");
            return r;
        }

        private static ToolCallTelemetry ToolCall(string? id, string name, string arguments, string result, int step, bool error, bool malformed, int? exitCode, double? durationMs)
        {
            ToolCallTelemetry t = new ToolCallTelemetry
            {
                CallId = id,
                Name = name,
                Arguments = arguments,
                ArgumentsBytes = Bytes(arguments),
                Result = result,
                ResultBytes = Bytes(result),
                Step = step,
                IsError = error,
                Valid = !malformed,
                ExitCode = exitCode,
                DurationMs = durationMs,
                Status = error || malformed ? TelemetryStatusEnum.Failed : TelemetryStatusEnum.Ok
            };
            if (exitCode == null) t.SetMissing(TelemetryMissingEnum.NotApplicable, "exitCode");
            return t;
        }

        private static void Sampling(RequestTelemetry r, SamplingSettings? s)
        {
            r.Temperature = s?.Temperature;
            r.TopP = s?.TopP;
            r.MaxTokens = s?.MaxTokens;
            r.ReasoningEffort = s?.ReasoningEffort;
            r.SamplingSeed = s?.Seed;
            // The provider's own default applies to a setting that was not sent.
            r.SetMissing(TelemetryMissingEnum.NotApplicable, "temperature", "topP", "maxTokens", "reasoningEffort", "samplingSeed");
        }

        private static void Unset(TelemetryRecord r, long? value, string field)
        {
            if (value == null) r.SetMissing(TelemetryMissingEnum.NotApplicable, field);
        }
    }
}
