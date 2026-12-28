namespace Waffle.Performance
{
    using System.Threading;
    using System.Threading.Tasks;

    /// <summary>
    /// A subject that can ask its endpoint how much context it serves. The context-window probe uses it.
    /// Implementations must be thread safe.
    /// </summary>
    public interface IContextWindowSource
    {
        /// <summary>
        /// Ask the endpoint. An endpoint that does not answer gives a report without findings, not an exception.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Report. Not null.</returns>
        /// <exception cref="System.OperationCanceledException">Canceled.</exception>
        Task<ContextWindowReport> DiscoverContextWindowAsync(CancellationToken token);

        /// <summary>
        /// Ask the endpoint at the start of a run, when the model may be loaded. Some servers choose the context window of a model only
        /// when they load it, and report it only then. By default the same as <see cref="DiscoverContextWindowAsync"/>.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Report. Not null.</returns>
        /// <exception cref="System.OperationCanceledException">Canceled.</exception>
        Task<ContextWindowReport> LoadContextWindowAsync(CancellationToken token)
        {
            return DiscoverContextWindowAsync(token);
        }
    }
}
