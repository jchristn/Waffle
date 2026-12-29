namespace Waffle.Server.Core.Enums
{
    /// <summary>
    /// What to do with several tests.
    /// </summary>
    public enum TestActionEnum
    {
        /// <summary>
        /// Use them in runs.
        /// </summary>
        Enable,

        /// <summary>
        /// Leave them out of runs.
        /// </summary>
        Disable,

        /// <summary>
        /// Delete own tests.
        /// </summary>
        Delete,

        /// <summary>
        /// Bring back the originals of factory tests.
        /// </summary>
        Restore,

        /// <summary>
        /// Copy them into an own suite.
        /// </summary>
        Copy,

        /// <summary>
        /// Move own tests to another own suite.
        /// </summary>
        Move,

        /// <summary>
        /// Undo a deletion or a restore.
        /// </summary>
        PutBack
    }
}
