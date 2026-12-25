namespace Waffle.Hosting
{
    /// <summary>
    /// Why a request is sent.
    /// </summary>
    public enum RequestPurposeEnum
    {
        /// <summary>
        /// To the model under evaluation.
        /// </summary>
        Subject,

        /// <summary>
        /// To the judge.
        /// </summary>
        Judge,

        /// <summary>
        /// A performance measurement.
        /// </summary>
        Performance,

        /// <summary>
        /// A command in a workspace.
        /// </summary>
        Workspace
    }
}
