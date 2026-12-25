namespace Waffle.Server.Core.Jobs
{
    using System.Threading;
    using System.Threading.Tasks;

    /// <summary>
    /// Does one kind of background work. A job may run again after a crash, so a handler must be repeatable.
    /// </summary>
    public interface IJobHandler
    {
        /// <summary>
        /// Kind of job.
        /// </summary>
        string Kind { get; }

        /// <summary>
        /// Do the work. An exception fails the attempt.
        /// </summary>
        /// <param name="context">Job and progress.</param>
        /// <param name="token">Cancelled when the job is cancelled, its lease is lost or the server stops.</param>
        /// <returns>Task.</returns>
        Task RunAsync(JobContext context, CancellationToken token);
    }
}
