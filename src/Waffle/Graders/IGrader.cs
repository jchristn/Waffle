namespace Waffle.Graders
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;

    /// <summary>
    /// Turns a trial transcript into check results. Implementations must be stateless or thread safe, because trials
    /// are graded concurrently.
    /// </summary>
    public interface IGrader
    {
        /// <summary>
        /// Grader type, as named in suite files (for example constraints).
        /// </summary>
        string Type { get; }

        /// <summary>
        /// Grade one trial against the checks in the context's grader spec.
        /// </summary>
        /// <param name="context">Grading context. Not null.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>One or more check results per check spec.</returns>
        /// <exception cref="ArgumentNullException">Context is null.</exception>
        /// <exception cref="Waffle.Exceptions.GraderException">The spec is invalid for this grader.</exception>
        Task<List<CheckResult>> GradeAsync(GradingContext context, CancellationToken token);
    }
}
