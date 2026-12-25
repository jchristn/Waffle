namespace Waffle.Performance
{
    using System;
    using System.Security.Cryptography;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Exceptions;

    /// <summary>
    /// Measures how fast a model answers: latency, throughput, the effect of input size and of simultaneous requests, and
    /// the context the endpoint serves. It runs by itself and never affects a behavior score. Thread safe.
    /// </summary>
    public class PerformanceEvaluator
    {
        /// <summary>
        /// Work out what a request will do, without sending anything.
        /// </summary>
        /// <param name="request">Request. Not null.</param>
        /// <returns>Plan.</returns>
        /// <exception cref="ArgumentNullException">Request is null.</exception>
        /// <exception cref="WaffleConfigurationException">The request is invalid.</exception>
        public PerformancePlan Plan(PerformanceRequest request)
        {
            ArgumentNullException.ThrowIfNull(request);
            return PerformancePlanner.Plan(request);
        }

        /// <summary>
        /// Measure. When canceled, or stopped by a time or usage limit, it returns what was measured so far, marked
        /// incomplete.
        /// </summary>
        /// <param name="request">Request. Not null.</param>
        /// <param name="progress">Receives progress after each attempt, or null. With simultaneous requests it is called
        /// from several threads.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Result.</returns>
        /// <exception cref="ArgumentNullException">Request is null.</exception>
        /// <exception cref="WaffleConfigurationException">The request is invalid.</exception>
        public async Task<PerformanceResult> RunAsync(PerformanceRequest request, IProgress<PerformanceProgress>? progress, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(request);
            PerformancePlan plan = PerformancePlanner.Plan(request);
            int seed = request.Seed ?? RandomNumberGenerator.GetInt32(Int32.MaxValue);
            using (PerformanceRunner runner = new PerformanceRunner(request, plan, seed, progress, token))
            {
                return await runner.RunAsync().ConfigureAwait(false);
            }
        }
    }
}
