namespace Waffle.Server.Core.Enums
{
    /// <summary>
    /// Several states of runs that belong together.
    /// </summary>
    public enum RunStateGroupEnum
    {
        /// <summary>
        /// Has not ended: queued, waiting for a runner, running, pausing, paused or cancelling.
        /// </summary>
        Open,

        /// <summary>
        /// Ended without all of its results: failed or incomplete.
        /// </summary>
        Unsuccessful
    }
}
