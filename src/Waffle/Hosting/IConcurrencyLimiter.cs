namespace Waffle.Hosting
{
    using System;
    using System.Threading;
    using System.Threading.Tasks;

    /// <summary>
    /// Decides when a request may be sent, across every run that shares the limiter. A lease covers one attempt and is
    /// released before a retry waits. Implementations must be thread safe.
    /// </summary>
    public interface IConcurrencyLimiter
    {
        /// <summary>
        /// Wait for a place.
        /// </summary>
        /// <param name="request">What is about to run. Not null.</param>
        /// <param name="token">Cancellation token. Cancelling gives up the place in the queue.</param>
        /// <returns>A lease. Dispose it when the work ends.</returns>
        Task<IDisposable> AcquireAsync(ConcurrencyRequest request, CancellationToken token);
    }
}
