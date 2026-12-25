namespace Waffle.Runner.Link
{
    /// <summary>
    /// State of the link to the server.
    /// </summary>
    public enum RunnerLinkStateEnum
    {
        /// <summary>
        /// Not connected; the runner will try again.
        /// </summary>
        Offline,

        /// <summary>
        /// Opening the link.
        /// </summary>
        Connecting,

        /// <summary>
        /// The server accepted the handshake.
        /// </summary>
        Connected,

        /// <summary>
        /// The server refused the link; the runner will try again after a longer wait.
        /// </summary>
        Refused,

        /// <summary>
        /// The runner is not trying to connect.
        /// </summary>
        Stopped
    }
}
