namespace Waffle.Cli.Arguments
{
    using System;

    /// <summary>
    /// Thrown when the command line is invalid. The CLI prints the message and usage and exits with code 2.
    /// </summary>
    public class CliUsageException : Exception
    {
        /// <summary>
        /// Instantiate the exception.
        /// </summary>
        /// <param name="message">Message with context.</param>
        public CliUsageException(string message) : base(CliGuard.NotNull(message, nameof(message)))
        {
        }
    }
}
