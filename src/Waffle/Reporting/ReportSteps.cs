namespace Waffle.Reporting
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// What a report has results of. The requested selection says something only when there are cases. Thread safe (stateless).
    /// </summary>
    public static class ReportSteps
    {
        /// <summary>
        /// The cases.
        /// </summary>
        public const string Behavior = "behavior";

        /// <summary>
        /// The measurement of performance.
        /// </summary>
        public const string Performance = "performance";

        /// <summary>
        /// The tasks of task packs.
        /// </summary>
        public const string Packs = "packs";

        /// <summary>
        /// Every step, in the order in which a run does them.
        /// </summary>
        public static IReadOnlyList<string> All { get; } = new List<string> { Behavior, Performance, Packs };

        /// <summary>
        /// The steps of a report.
        /// </summary>
        /// <param name="report">Report. Not null.</param>
        /// <returns>Steps in the order of <see cref="All"/>. Empty for a report without results.</returns>
        /// <exception cref="ArgumentNullException">Report is null.</exception>
        public static List<string> Of(EvaluationReport report)
        {
            ArgumentNullException.ThrowIfNull(report);
            List<string> ret = new List<string>();
            if (report.Cases.Count > 0) ret.Add(Behavior);
            if (report.Performance != null) ret.Add(Performance);
            if (report.Packs != null) ret.Add(Packs);
            return ret;
        }

        /// <summary>
        /// What a report without cases shows instead of its selection, in English.
        /// </summary>
        /// <param name="report">Report. Not null.</param>
        /// <returns>Text such as "task packs", or null when the selection says it: with cases, and without any results.</returns>
        /// <exception cref="ArgumentNullException">Report is null.</exception>
        public static string? WithoutCases(EvaluationReport report)
        {
            List<string> steps = Of(report);
            return steps.Count < 1 || steps.Contains(Behavior) ? null : String.Join(", ", steps.ConvertAll(s => s == Packs ? "task packs" : s));
        }
    }
}
