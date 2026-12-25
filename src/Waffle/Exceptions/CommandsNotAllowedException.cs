namespace Waffle.Exceptions
{
    /// <summary>
    /// Thrown when a task pack needs to run commands and nobody has allowed it.
    /// </summary>
    public class CommandsNotAllowedException : WaffleException
    {
        /// <summary>
        /// Instantiate the exception.
        /// </summary>
        /// <param name="message">Message with context.</param>
        public CommandsNotAllowedException(string message) : base(message)
        {
        }
    }
}
