namespace Waffle.Server.Core.Runners
{
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Runner.Protocol;

    /// <summary>
    /// An open link to a runner.
    /// </summary>
    public interface IRunnerConnection
    {
        /// <summary>
        /// Send a message.
        /// </summary>
        /// <param name="message">Message.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>True when it was handed to the network, false when the link is gone.</returns>
        Task<bool> SendAsync(RunnerMessage message, CancellationToken token = default);

        /// <summary>
        /// Close the link.
        /// </summary>
        /// <param name="code">Close status.</param>
        /// <param name="reason">Reason.</param>
        /// <returns>Task.</returns>
        Task CloseAsync(int code, string reason);
    }
}
