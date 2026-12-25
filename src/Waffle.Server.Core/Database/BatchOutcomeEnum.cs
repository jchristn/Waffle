namespace Waffle.Server.Core.Database
{
    /// <summary>
    /// What happened to a batch.
    /// </summary>
    public enum BatchOutcomeEnum
    {
        /// <summary>
        /// Stored.
        /// </summary>
        Applied,

        /// <summary>
        /// The same batch was stored before; nothing changed.
        /// </summary>
        Duplicate,

        /// <summary>
        /// It came from an older execution attempt, or its run no longer exists; nothing changed.
        /// </summary>
        Stale
    }
}
