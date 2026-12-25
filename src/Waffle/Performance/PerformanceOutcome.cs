namespace Waffle.Performance
{
    using System;
    using System.Linq;
    using Waffle.Reporting;

    /// <summary>
    /// Tells whether the performance step of a run did what it should. Thread safe (stateless).
    /// </summary>
    public static class PerformanceOutcome
    {
        /// <summary>
        /// Why the performance step of a report has no complete result.
        /// </summary>
        /// <param name="report">Report. Not null.</param>
        /// <returns>The warning that says so, or null when the step is complete, was not wanted or was left out by the host.</returns>
        /// <exception cref="ArgumentNullException">report is null.</exception>
        public static ReportMessage? Problem(EvaluationReport report)
        {
            ArgumentNullException.ThrowIfNull(report);
            return report.Messages?.FirstOrDefault(IsProblem);
        }

        /// <summary>
        /// Remove the warnings that say so, for a run that is only paused and measures again.
        /// </summary>
        /// <param name="report">Report, which is changed. Not null.</param>
        /// <exception cref="ArgumentNullException">report is null.</exception>
        public static void Forget(EvaluationReport report)
        {
            ArgumentNullException.ThrowIfNull(report);
            if (report.Messages == null) return;
            foreach (ReportMessage message in report.Messages.Where(IsProblem).ToList())
            {
                report.Messages.Remove(message);
                report.Warnings.Remove(message.Text);
            }
        }

        private static bool IsProblem(ReportMessage? message)
        {
            string? step;
            // A report from outside can hold anything.
            if (message == null || !message.Parameters.TryGetValue("step", out step) || step != "performance") return false;
            return message.Code == ReportMessageCodes.StepIncomplete || message.Code == ReportMessageCodes.StepFailed || message.Code == ReportMessageCodes.StepSkipped || message.Code == ReportMessageCodes.StepStopped;
        }
    }
}
