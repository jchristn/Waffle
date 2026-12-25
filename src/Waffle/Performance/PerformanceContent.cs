namespace Waffle.Performance
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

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
            // The longest first, because one error can be part of another.
            List<string> errors = result.Samples.Select(s => s.Error).Where(e => !String.IsNullOrEmpty(e) && e != Removed).Select(e => e!).Distinct(StringComparer.Ordinal).OrderByDescending(e => e.Length).ToList();
            foreach (PerformanceSample sample in result.Samples) if (sample.Error != null) sample.Error = Removed;
            foreach (PerformanceWorkload workload in result.Workloads) workload.IncompleteReason = Without(workload.IncompleteReason, errors);
            result.IncompleteReasons = result.IncompleteReasons.ConvertAll(r => Without(r, errors)!);
            result.Warnings = result.Warnings.ConvertAll(w => Without(w, errors)!);
        }

        private static string? Without(string? text, List<string> errors)
        {
            if (text == null) return null;
            foreach (string error in errors) text = text.Replace(error, Removed, StringComparison.Ordinal);
            return text;
        }
    }
}
