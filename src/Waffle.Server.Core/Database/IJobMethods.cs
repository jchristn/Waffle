namespace Waffle.Server.Core.Database
{
    using System;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Server.Core.Models;

    /// <summary>
    /// Storage of jobs.
    /// </summary>
    public interface IJobMethods : IEntityMethods<Job>
    {
        /// <summary>
        /// Take the oldest waiting job, or one whose lease ran out. Only one of several callers gets a job.
        /// </summary>
        /// <param name="owner">Worker.</param>
        /// <param name="leaseUntilUtc">End of the lease.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Job or null.</returns>
        Task<Job?> ClaimAsync(string owner, DateTime leaseUntilUtc, CancellationToken token = default);

        /// <summary>
        /// Store the progress of a job and extend its lease.
        /// </summary>
        /// <param name="job">Job with its progress and cursor.</param>
        /// <param name="owner">Worker that holds it.</param>
        /// <param name="leaseUntilUtc">New end of the lease.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>The job as stored, or null when the worker no longer holds it.</returns>
        Task<Job?> RenewAsync(Job job, string owner, DateTime leaseUntilUtc, CancellationToken token = default);

        /// <summary>
        /// End a job, or queue it again, when the worker still holds it.
        /// </summary>
        /// <param name="job">Job with its result.</param>
        /// <param name="owner">Worker that holds it.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>False when the worker no longer holds it.</returns>
        Task<bool> FinishAsync(Job job, string owner, CancellationToken token = default);

        /// <summary>
        /// Ask for cancellation. A waiting job is cancelled at once.
        /// </summary>
        /// <param name="id">Job.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>The job, or null when it already ended.</returns>
        Task<Job?> CancelAsync(string id, CancellationToken token = default);

        /// <summary>
        /// Read the waiting or running job with a purpose key.
        /// </summary>
        /// <param name="purposeKey">Key.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Job or null.</returns>
        Task<Job?> ReadActiveAsync(string purposeKey, CancellationToken token = default);

        /// <summary>
        /// Queue a failed or cancelled job again, with all its attempts.
        /// </summary>
        /// <param name="id">Job.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Job, or null when it is in another state.</returns>
        Task<Job?> RequeueAsync(string id, CancellationToken token = default);

        /// <summary>
        /// Delete jobs that ended before a time, and the references to their files.
        /// </summary>
        /// <param name="utc">Time.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Number of jobs.</returns>
        Task<long> DeleteEndedAsync(DateTime utc, CancellationToken token = default);
    }
}
