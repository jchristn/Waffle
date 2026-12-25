namespace Waffle.Hosting
{
    using System;
    using System.Threading;
    using System.Threading.Tasks;

    /// <summary>
    /// A lease for a whole run whose limiter can still hold back single requests, for example while the host pauses the run.
    /// The limiter is not asked for a place again while the lease is held, so without this it could not. Leases do not have
    /// to implement it. Implementations must be thread safe.
    /// </summary>
    public interface IRunLease : IConcurrencyLease
    {
        /// <summary>
        /// Called before each request under the lease, retries included, and not counted toward the time limits of an attempt
        /// or a trial. Return when the request may be sent. Must not wait for a place of the limiter that gave the lease,
        /// which could be held by this run.
        /// </summary>
        /// <param name="request">What is about to be sent. Its Scope is Request. Not null.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        /// <exception cref="OperationCanceledException">Canceled while waiting.</exception>
        Task EnterAsync(ConcurrencyRequest request, CancellationToken token);
    }
}
