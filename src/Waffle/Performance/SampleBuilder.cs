namespace Waffle.Performance
{
    using System;
    using System.Linq;
    using Waffle.Exceptions;
    using Waffle.Execution;
    using Waffle.Subjects;

    /// <summary>
    /// Fills a sample from what a subject returned or threw. Thread safe (stateless).
    /// </summary>
    internal static class SampleBuilder
    {
        private const string _Failed = "the request failed";
        private const string _NotMeasured = "the subject does not measure it";

        internal static void Succeed(PerformanceSample sample, SubjectRequest request, SubjectResponse response, string? provider, double elapsedMs, double minimumWindowMs)
        {
            ArgumentNullException.ThrowIfNull(sample);
            ArgumentNullException.ThrowIfNull(request);
            ArgumentNullException.ThrowIfNull(response);
            sample.Succeeded = true;
            sample.FinishReason = response.FinishReason;
            SubjectExchange? x = response.Exchange;
            Times(sample, x, elapsedMs);
            if (sample.FirstOutputMs == null)
            {
                string reason = NoFirstOutput(request, x);
                sample.Missing["firstOutputMs"] = reason;
                sample.Missing["lastOutputMs"] = reason;
            }
            Tokens(sample, request, response, provider);
            Rates(sample, x, minimumWindowMs);
        }

        internal static void Fail(PerformanceSample sample, SubjectException ex, string error, double elapsedMs)
        {
            ArgumentNullException.ThrowIfNull(sample);
            ArgumentNullException.ThrowIfNull(ex);
            sample.Failure = ex.Failure;
            sample.Error = error;
            Times(sample, ex.Exchange, elapsedMs);
            foreach (string name in new string[] { "firstOutputMs", "lastOutputMs" })
                if (sample.FirstOutputMs == null) sample.Missing[name] = _Failed;
            foreach (string name in new string[] { "inputTokens", "cachedInputTokens", "outputTokens", "reasoningTokens", "outputTokensPerSecond", "endToEndTokensPerSecond" })
                sample.Missing[name] = _Failed;
        }

        private static void Times(PerformanceSample sample, SubjectExchange? x, double elapsedMs)
        {
            sample.Exchange = x;
            sample.TotalMs = x != null ? x.TotalMs : elapsedMs;
            sample.HeadersMs = x?.HeadersMs;
            sample.FirstByteMs = x?.FirstByteMs;
            sample.FirstOutputMs = x?.FirstOutputMs;
            sample.LastOutputMs = x?.LastOutputMs;
            string reason = x == null ? _NotMeasured : sample.Succeeded ? "no body arrived" : _Failed;
            if (sample.HeadersMs == null) sample.Missing["headersMs"] = reason;
            if (sample.FirstByteMs == null) sample.Missing["firstByteMs"] = reason;
        }

        private static string NoFirstOutput(SubjectRequest request, SubjectExchange? x)
        {
            if (x == null) return _NotMeasured;
            if (x.Streamed) return "the response contained no output";
            if (request.Streaming == StreamingModeEnum.Off) return "streaming was off";
            // Auto stops asking once an endpoint has refused.
            return x.StreamRefused || !x.StreamRequested ? "the endpoint refused streaming" : "the endpoint did not stream";
        }

        private static void Tokens(PerformanceSample sample, SubjectRequest request, SubjectResponse response, string? provider)
        {
            TokenUsage? u = response.Usage;
            long input = u == null ? 0 : u.InputTokens;
            // Anthropic counts cached input apart from the rest; the other providers include it.
            if (u != null && provider == "anthropic") input += (u.CachedInputTokens ?? 0) + (u.CacheWriteTokens ?? 0);
            sample.InputTokensSource = input > 0 ? TokenCountSourceEnum.Reported : TokenCountSourceEnum.Estimated;
            sample.InputTokens = input > 0 ? input : RequestGateway.EstimateTokens(request);
            sample.CachedInputTokens = u?.CachedInputTokens;
            if (sample.CachedInputTokens == null) sample.Missing["cachedInputTokens"] = "not reported by the endpoint";

            long seen = RequestGateway.EstimateTokens(response.Content) + RequestGateway.EstimateTokens(response.Reasoning) + response.ToolCalls.Sum(c => RequestGateway.EstimateTokens(c.ArgumentsJson) + 4);
            bool reported = u != null && (u.OutputTokens > 0 || seen == 0);
            sample.ReasoningTokens = u?.ReasoningTokens;
            if (sample.ReasoningTokens == null) sample.Missing["reasoningTokens"] = "not reported by the endpoint";
            sample.OutputTokensSource = reported ? TokenCountSourceEnum.Reported : TokenCountSourceEnum.Estimated;
            // Gemini counts thinking apart from the answer; the other providers include it.
            sample.OutputTokens = reported ? u!.OutputTokens + (provider == "gemini" ? u.ReasoningTokens ?? 0 : 0) : seen;
        }

        private static void Rates(PerformanceSample sample, SubjectExchange? x, double minimumWindowMs)
        {
            long output = sample.OutputTokens ?? 0;
            if (output < 1)
            {
                sample.Missing["outputTokensPerSecond"] = "the response contained no output";
                sample.Missing["endToEndTokensPerSecond"] = "the response contained no output";
                return;
            }
            if (sample.TotalMs > 0) sample.EndToEndTokensPerSecond = output / (sample.TotalMs.Value / 1000.0);
            else sample.Missing["endToEndTokensPerSecond"] = "the response took no measurable time";

            if (sample.FirstOutputMs == null || sample.LastOutputMs == null)
            {
                sample.Missing["outputTokensPerSecond"] = sample.Missing["firstOutputMs"];
                return;
            }
            // Reasoning that was not streamed happened before the first output.
            long hidden = x != null && x.FirstReasoningMs == null && sample.OutputTokensSource == TokenCountSourceEnum.Reported ? sample.ReasoningTokens ?? 0 : 0;
            long after = output - hidden - 1;
            double window = sample.LastOutputMs.Value - sample.FirstOutputMs.Value;
            if (after < 1) sample.Missing["outputTokensPerSecond"] = "fewer than two output tokens were streamed";
            else if (window <= 0 || window < minimumWindowMs) sample.Missing["outputTokensPerSecond"] = "the output arrived all at once";
            else sample.OutputTokensPerSecond = after / (window / 1000.0);
        }
    }
}
