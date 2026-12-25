namespace Waffle.Server.Core.Enums
{
    /// <summary>
    /// Where the results of a run came from.
    /// </summary>
    public enum RunSourceEnum
    {
        /// <summary>
        /// Executed for this server.
        /// </summary>
        Server,

        /// <summary>
        /// Imported report.
        /// </summary>
        Import,

        /// <summary>
        /// Judging repeated over the transcripts of another run.
        /// </summary>
        Replay
    }
}
