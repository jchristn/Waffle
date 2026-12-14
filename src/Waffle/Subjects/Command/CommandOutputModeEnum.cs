namespace Waffle.Subjects.Command
{
    /// <summary>
    /// How a command subject's response is read.
    /// </summary>
    public enum CommandOutputModeEnum
    {
        /// <summary>
        /// The whole of standard output, trimmed.
        /// </summary>
        Text,

        /// <summary>
        /// Standard output parsed as JSON and read at OutputPath.
        /// </summary>
        Json
    }
}
