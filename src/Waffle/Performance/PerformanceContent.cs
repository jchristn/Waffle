namespace Waffle.Performance
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Reporting;

    /// <summary>
    /// Takes texts out of a performance result that can quote a prompt or a reply. Thread safe (stateless).
    /// </summary>
    public static class PerformanceContent
    {
        /// <summary>
        /// What stands in place of a removed text.
        /// </summary>
        public const string Removed = "removed";

        /// <summary>
        /// Remove request and response bodies. Times, sizes and counts stay.
        /// </summary>
        /// <param name="result">Result, which is changed. Not null.</param>
        /// <exception cref="ArgumentNullException">result is null.</exception>
        public static void RemoveBodies(PerformanceResult result)
        {
            ArgumentNullException.ThrowIfNull(result);
            foreach (PerformanceSample sample in result.Samples)
            {
                if (sample.Exchange == null) continue;
                sample.Exchange.RequestBody = null;
                sample.Exchange.ResponseBody = null;
                sample.Exchange.Parts = null;
            }
        }

        /// <summary>
        /// Remove bodies and error messages, also where the result repeats an error in a reason. The kind of each failure stays.
        /// </summary>
        /// <param name="result">Result, which is changed. Not null.</param>
        /// <exception cref="ArgumentNullException">result is null.</exception>
        public static void Remove(PerformanceResult result)
        {
            ArgumentNullException.ThrowIfNull(result);
            RemoveBodies(result);
            List<string> errors = Errors(result);
            foreach (PerformanceSample sample in result.Samples) if (sample.Error != null) sample.Error = Removed;
            foreach (PerformanceWorkload workload in result.Workloads) workload.IncompleteReason = Without(workload.IncompleteReason, errors);
            result.IncompleteReasons = result.IncompleteReasons.ConvertAll(r => Without(r, errors)!);
            result.Warnings = result.Warnings.ConvertAll(w => Without(w, errors)!);
            if (result.ContextWindow != null) result.ContextWindow.Reason = Without(result.ContextWindow.Reason, errors);
            foreach (ReportMessage message in result.Messages ?? new List<ReportMessage>())
            {
                message.Text = Without(message.Text, errors)!;
                foreach (string name in message.Parameters.Keys.ToList()) message.Parameters[name] = Without(message.Parameters[name], errors)!;
            }
        }

        /// <summary>
        /// Take the error messages of the samples out of the warnings of a report about the step, which repeat them. The samples
        /// keep them. A run shows its warnings also to people who may not read prompts and replies.
        /// </summary>
        /// <param name="report">Report, which is changed. Not null.</param>
        /// <exception cref="ArgumentNullException">report is null.</exception>
        public static void RemoveFromWarnings(EvaluationReport report)
        {
            ArgumentNullException.ThrowIfNull(report);
            if (report.Performance == null) return;
            List<string> errors = Errors(report.Performance);
            foreach (ReportMessage message in (report.Messages ?? new List<ReportMessage>()).Where(m => m != null && m.Code == ReportMessageCodes.StepIncomplete))
            {
                string before = message.Text;
                message.Text = Without(before, errors)!;
                string? error;
                if (message.Parameters.TryGetValue("error", out error)) message.Parameters["error"] = Without(error, errors)!;
                for (int i = 0; i < report.Warnings.Count; i++) if (report.Warnings[i] == before) report.Warnings[i] = message.Text;
            }
        }

        private static List<string> Errors(PerformanceResult result)
        {
            // The longest first, because one error can be part of another.
            // The lookup of the context size is no sample, and its error is only in the message.
            IEnumerable<string?> lookup = (result.Messages ?? new List<ReportMessage>()).Where(m => m.Code == ReportMessageCodes.ContextNotReached).Select(m => m.Parameters.GetValueOrDefault("error"));
            return result.Samples.Select(s => s.Error).Concat(lookup).Where(e => !String.IsNullOrEmpty(e) && e != Removed).Select(e => e!).Distinct(StringComparer.Ordinal).OrderByDescending(e => e.Length).ToList();
        }

        private static string? Without(string? text, List<string> errors)
        {
            if (text == null) return null;
            foreach (string error in errors) text = text.Replace(error, Removed, StringComparison.Ordinal);
            return text;
        }
    }
}
