namespace Waffle.Subjects
{
    using System.Threading;
    using System.Threading.Tasks;

    /// <summary>
    /// A subject whose endpoint can tell which build of a model it serves.
    /// </summary>
    public interface IModelDescriber
    {
        /// <summary>
        /// Ask the endpoint about the model. No tokens are used.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>What it tells, or null when it tells nothing. A failure of the endpoint is no exception.</returns>
        /// <exception cref="System.OperationCanceledException">Canceled.</exception>
        Task<ModelDescription?> DescribeModelAsync(CancellationToken token);
    }
}
