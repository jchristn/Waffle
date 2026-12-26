namespace Waffle.Performance
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using Waffle.Reporting;

    /// <summary>
    /// The sentences of a performance result that say why something was not measured, with their codes. Thread safe (stateless).
    /// </summary>
    internal static class PerformanceMessages
    {
        // Put before the sentence in a list that covers several workloads.
        private const string _Workload = "workload";

        internal static ReportMessage AboveSetting(long needed, long limit)
        {
            return new ReportMessage(ReportMessageCodes.WorkloadAboveMaxContext, "needs about " + N(needed) + " tokens of context, above maxContextTokens of " + N(limit)).With("needed", needed).With("limit", limit);
        }

        internal static ReportMessage AboveEndpoint(long needed, long limit, string source)
        {
            return new ReportMessage(ReportMessageCodes.WorkloadAboveEndpointContext, "needs about " + N(needed) + " tokens of context, and the endpoint reports " + N(limit) + " (" + source + ")")
                .With("needed", needed).With("limit", limit).With("source", source);
        }

        internal static ReportMessage AboveConcurrency(long needed, long limit)
        {
            return new ReportMessage(ReportMessageCodes.WorkloadAboveConcurrency, "needs " + N(needed) + " simultaneous requests, and " + N(limit) + " are allowed").With("needed", needed).With("limit", limit);
        }

        internal static ReportMessage Canceled()
        {
            return new ReportMessage(ReportMessageCodes.MeasurementCanceled, "canceled");
        }

        internal static ReportMessage TimeLimit(string setting, int seconds)
        {
            return new ReportMessage(ReportMessageCodes.MeasurementTimeLimit, setting + " of " + N(seconds) + " reached").With("setting", setting).With("seconds", seconds);
        }

        internal static ReportMessage Budget(string text, Dictionary<string, string> values)
        {
            ArgumentNullException.ThrowIfNull(values);
            ReportMessage ret = new ReportMessage(ReportMessageCodes.BudgetReached, text);
            foreach (KeyValuePair<string, string> v in values) ret.With(v.Key, v.Value);
            return ret;
        }

        internal static ReportMessage FailuresInARow(int failures, bool nothingSucceeded, string? error)
        {
            string text = (nothingSucceeded ? "nothing succeeded; " : "") + "stopped after " + N(failures) + " failed iterations in a row: " + error;
            return new ReportMessage(nothingSucceeded ? ReportMessageCodes.MeasurementNothingSucceeded : ReportMessageCodes.WorkloadFailuresInARow, text).With("failures", failures).With("error", error);
        }

        internal static ReportMessage NotReached(int attempts, string? error)
        {
            return new ReportMessage(ReportMessageCodes.EndpointNotReached, "the endpoint cannot be reached, so measuring stopped after " + N(attempts) + " attempts: " + error).With("attempts", attempts).With("error", error);
        }

        internal static ReportMessage IterationsMissing()
        {
            return new ReportMessage(ReportMessageCodes.WorkloadIterationsMissing, "not every iteration ran");
        }

        internal static ReportMessage NoSuccess()
        {
            return new ReportMessage(ReportMessageCodes.WorkloadNoSuccess, "no request succeeded");
        }

        internal static ReportMessage NoTimeouts()
        {
            return new ReportMessage(ReportMessageCodes.TimeoutsNoSuccess, "no measured request succeeded");
        }

        internal static ReportMessage TimeoutsMaybeShort()
        {
            return new ReportMessage(ReportMessageCodes.TimeoutsMaybeShort, "Some requests timed out. They are not part of the timeout suggestions, which may therefore be too short.");
        }

        internal static ReportMessage ContextNotSupported(string provider)
        {
            return new ReportMessage(ReportMessageCodes.ContextNotSupported, "reading the context size is not supported for " + provider + " subjects").With("provider", provider);
        }

        internal static ReportMessage ContextNotReported(string? model)
        {
            return new ReportMessage(ReportMessageCodes.ContextNotReported, "the endpoint does not report a context size" + (model == null ? "" : " for " + model)).With("model", model);
        }

        internal static ReportMessage ContextNotReached(string error)
        {
            return new ReportMessage(ReportMessageCodes.ContextNotReached, "the endpoint could not be reached: " + error).With("error", error);
        }

        internal static ReportMessage ContextNoAnswer(int seconds)
        {
            return new ReportMessage(ReportMessageCodes.ContextNoAnswer, "the endpoint did not answer within " + N(seconds) + " seconds").With("seconds", seconds);
        }

        internal static ReportMessage ContextReportedSmaller(int reported, int configured)
        {
            return new ReportMessage(ReportMessageCodes.ContextReportedSmaller, "The endpoint reports a context of " + PerformancePlanner.Text(reported) + " tokens, less than the configured " + PerformancePlanner.Text(configured) + ". Longer prompts may fail or be cut.")
                .With("reported", reported).With("configured", configured);
        }

        internal static ReportMessage NoFirstOutput(string reason)
        {
            string code = reason switch
            {
                SampleBuilder.StreamingOff => ReportMessageCodes.FirstOutputStreamingOff,
                SampleBuilder.StreamingRefused or SampleBuilder.NotStreamed => ReportMessageCodes.FirstOutputNotStreamed,
                _ => ReportMessageCodes.FirstOutputNotMeasured
            };
            return new ReportMessage(code, "No first-output times: " + reason + ".");
        }

        internal static ReportMessage OutputTokensEstimated()
        {
            return new ReportMessage(ReportMessageCodes.OutputTokensEstimated, "The endpoint did not report output tokens for every request, so some rates rest on estimates.");
        }

        internal static ReportMessage InputSizeDiffers(string workload, long target, long counted)
        {
            return new ReportMessage(ReportMessageCodes.InputSizeDiffers, workload + " aimed for " + PerformancePlanner.Text(target) + " input tokens; the endpoint counted " + PerformancePlanner.Text(counted) + ".")
                .With("target", target).With("counted", counted).With(_Workload, workload);
        }

        internal static ReportMessage NotAlone()
        {
            return new ReportMessage(ReportMessageCodes.MeasurementNotAlone, "The limiter could not keep other work off the host, so the times may include waiting for it.");
        }

        internal static ReportMessage Shared(double waitMs, int workloads, IReadOnlyCollection<string> runs)
        {
            Guard.NotNull(runs, nameof(runs));
            string text = "Other work used the same host during the measurement, and requests waited " + (waitMs / 1000).ToString("0.0", CultureInfo.InvariantCulture) + " s for it. The times leave this out.";
            if (workloads > 0) text += " Rates of simultaneous requests are missing for " + N(workloads) + (workloads == 1 ? " workload." : " workloads.");
            string named = String.Join(", ", runs.Take(10));
            if (named.Length > 0) text += " The other work included " + named + ".";
            ReportMessage ret = new ReportMessage(ReportMessageCodes.MeasurementShared, text).With("waitMs", (long)Math.Round(waitMs)).With("workloads", workloads);
            return named.Length > 0 ? ret.With("runs", named) : ret;
        }

        internal static ReportMessage AllSkipped()
        {
            return new ReportMessage(ReportMessageCodes.WorkloadsAllSkipped, "every workload was skipped");
        }

        /// <summary>
        /// The same reason in a sentence that names its workload.
        /// </summary>
        internal static ReportMessage For(string workload, ReportMessage reason, string before, string after)
        {
            ArgumentNullException.ThrowIfNull(reason);
            ReportMessage ret = new ReportMessage(reason.Code, workload + before + reason.Text + after);
            foreach (KeyValuePair<string, string> v in reason.Parameters) ret.With(v.Key, v.Value);
            return ret.With(_Workload, workload);
        }

        /// <summary>
        /// Codes for all sentences that a result holds, each once, or null when none has one.
        /// </summary>
        internal static List<ReportMessage>? Of(PerformanceResult result, IEnumerable<ReportMessage> known)
        {
            ArgumentNullException.ThrowIfNull(result);
            List<string?> texts = new List<string?>(result.IncompleteReasons);
            texts.AddRange(result.Warnings);
            texts.AddRange(result.Workloads.SelectMany(w => new string?[] { w.SkipReason, w.IncompleteReason }));
            texts.Add(result.Timeouts.Reason);
            texts.Add(result.ContextWindow?.Reason);
            return MessageLog.For(texts, known);
        }

        private static string N(long value)
        {
            return value.ToString(CultureInfo.InvariantCulture);
        }
    }
}
