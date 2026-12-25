namespace Waffle.Server.Core.Enums
{
    /// <summary>
    /// Link state of a runner.
    /// </summary>
    public enum RunnerStateEnum
    {
        /// <summary>
        /// Not connected.
        /// </summary>
        Offline,

        /// <summary>
        /// Connected.
        /// </summary>
        Online,

        /// <summary>
        /// Its credential no longer works.
        /// </summary>
        Revoked
    }
}
