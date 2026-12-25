namespace Waffle.Server.Core.Enums
{
    /// <summary>
    /// How a subject is reached.
    /// </summary>
    public enum SubjectAccessEnum
    {
        /// <summary>
        /// HTTP model endpoint.
        /// </summary>
        Api,

        /// <summary>
        /// Agent harness on a runner.
        /// </summary>
        Harness,

        /// <summary>
        /// Command defined on a runner.
        /// </summary>
        Command
    }
}
