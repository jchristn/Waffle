namespace Waffle.Server.Core.Jobs
{
    using System.Text.Json;
    using Waffle.Server.Core.Models;

    /// <summary>
    /// A job while it runs. The handler sets results on the job; the worker saves them.
    /// </summary>
    public sealed class JobContext
    {
        /// <summary>
        /// Job.
        /// </summary>
        public Job Job { get; }

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="job">Job.</param>
        public JobContext(Job job)
        {
            Job = Require.NotNull(job, nameof(job));
        }

        /// <summary>
        /// Read the input of the job.
        /// </summary>
        /// <typeparam name="T">Type.</typeparam>
        /// <returns>Input.</returns>
        public T Input<T>() where T : class
        {
            return ServerJson.Deserialize<T>(Job.Payload);
        }

        /// <summary>
        /// Report progress. The worker stores it with the next renewal of the lease.
        /// </summary>
        /// <param name="done">Units done, 0 or more.</param>
        /// <param name="total">Units in total, or null when unknown.</param>
        public void Progress(long done, long? total)
        {
            Job.ProgressDone = Require.AtLeastZero(done);
            Job.ProgressTotal = Require.AtLeastZero(total);
        }
    }
}
