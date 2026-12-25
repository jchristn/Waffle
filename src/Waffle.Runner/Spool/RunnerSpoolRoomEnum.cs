namespace Waffle.Runner.Spool
{
    /// <summary>
    /// How much room is left for unsent messages. The order matters.
    /// </summary>
    public enum RunnerSpoolRoomEnum
    {
        /// <summary>
        /// Everything is written.
        /// </summary>
        Plenty,

        /// <summary>
        /// Records are written without their content.
        /// </summary>
        NoContent,

        /// <summary>
        /// Only states, the report and the end of a run are written.
        /// </summary>
        NoRecords,

        /// <summary>
        /// Only states and the end of a run are written.
        /// </summary>
        Full
    }
}
