namespace Waffle.Runner.Service
{
    /// <summary>
    /// What starts the runner in the background.
    /// </summary>
    public enum RunnerServiceKindEnum
    {
        /// <summary>
        /// A launchd agent of the user, on macOS.
        /// </summary>
        Launchd,

        /// <summary>
        /// A systemd unit of the user, on Linux.
        /// </summary>
        Systemd,

        /// <summary>
        /// A scheduled task at logon, on Windows.
        /// </summary>
        TaskScheduler
    }
}
