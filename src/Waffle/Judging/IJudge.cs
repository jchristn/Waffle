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
        /// Prices of the judge, or null when they are not known, which is the default. Limits that count the judge use them, and
        /// without them a cost limit cannot count its part.
        /// </summary>
        PricingSettings? Pricing
        {
            get { return null; }
        }

        /// <summary>
        /// Grade one criterion. An implementation that sends requests asks JudgeRequest.Allowance for room before each of them.
        /// </summary>
        /// <param name="request">Request. Not null.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Verdict.</returns>
        /// <exception cref="ArgumentNullException">Request is null.</exception>
        /// <exception cref="Waffle.Exceptions.JudgeException">No verdict could be obtained after retries.</exception>
        Task<JudgeVerdict> EvaluateAsync(JudgeRequest request, CancellationToken token);
    }
}
