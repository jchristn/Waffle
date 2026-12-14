namespace Waffle.Judging
{
    using System;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Reporting;

    /// <summary>
    /// A second model that grades checks code cannot grade. Implementations must be thread safe.
    /// </summary>
    public interface IJudge
    {
        /// <summary>
        /// Describes the judge for the report. Never null.
        /// </summary>
        ReportJudge Info { get; }

        /// <summary>
        /// Number of requests sent to the judge so far.
        /// </summary>
        long Requests { get; }

        /// <summary>
        /// Grade one criterion.
        /// </summary>
        /// <param name="request">Request. Not null.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Verdict.</returns>
        /// <exception cref="ArgumentNullException">Request is null.</exception>
        /// <exception cref="Waffle.Exceptions.JudgeException">No verdict could be obtained after retries.</exception>
        Task<JudgeVerdict> EvaluateAsync(JudgeRequest request, CancellationToken token);
    }
}
