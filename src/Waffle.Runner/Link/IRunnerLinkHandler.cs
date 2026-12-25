namespace Waffle.Runner.Link
{
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Runner.Protocol;

    /// <summary>
    /// The side of the runner that the link talks to. Calls for one link come one at a time, except NextSequenced and
    /// BuildHeartbeat, which may overlap the others.
    /// </summary>
    public interface IRunnerLinkHandler
    {
        /// <summary>
        /// Make the first message of a link. The link sets the number of reconnects.
        /// </summary>
        /// <returns>Handshake.</returns>
        RunnerHandshake BuildHandshake();

        /// <summary>
        /// The server accepted the handshake.
        /// </summary>
        /// <param name="ack">Its answer. Not null.</param>
        /// <param name="token">Cancelled when the link closes.</param>
        /// <returns>Task.</returns>
        Task OnConnectedAsync(RunnerHandshakeAck ack, CancellationToken token);

        /// <summary>
        /// A message arrived. Return soon: the next message waits.
        /// </summary>
        /// <param name="message">Message. Not null.</param>
        /// <param name="token">Cancelled when the link closes.</param>
        /// <returns>Task.</returns>
        Task OnMessageAsync(RunnerMessage message, CancellationToken token);

        /// <summary>
        /// Make a heartbeat. The link sets its number and round trip.
        /// </summary>
        /// <returns>Heartbeat.</returns>
        RunnerHeartbeat BuildHeartbeat();

        /// <summary>
        /// The next sequenced message to send, as JSON.
        /// </summary>
        /// <returns>Text, or null when nothing is waiting or too much is unacknowledged.</returns>
        string? NextSequenced();

        /// <summary>
        /// The state of the link changed.
        /// </summary>
        /// <param name="state">New state.</param>
        /// <param name="code">Error code, or null.</param>
        /// <param name="reason">Reason, or null.</param>
        void OnStateChanged(RunnerLinkStateEnum state, string? code, string? reason);
    }
}
