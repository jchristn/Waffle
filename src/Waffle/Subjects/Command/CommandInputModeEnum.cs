namespace Waffle.Subjects.Command
{
    /// <summary>
    /// How the prompt reaches a command subject.
    /// </summary>
    public enum CommandInputModeEnum
    {
        /// <summary>
        /// Written to standard input.
        /// </summary>
        Stdin,

        /// <summary>
        /// Written to a temporary file whose path replaces {promptFile} in the arguments.
        /// </summary>
        File,

        /// <summary>
        /// Passed as one literal argument (replaces {prompt}, or appended), never through a shell.
        /// </summary>
        Arg
    }
}
