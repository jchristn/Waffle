namespace Waffle.Exceptions
{
    using System;

    /// <summary>
    /// Thrown by a workspace that cannot be reached, for example because the connection to its computer is gone. Nobody can
    /// tell then whether the work in it is good, so a task is couldNotRun and never the subject's failure. For a file or
    /// folder that is in the way of the work, throw SandboxException instead: that may be the subject's doing.
    /// </summary>
    public class WorkspaceUnavailableException : SandboxException
    {
        /// <summary>
        /// Instantiate the exception.
        /// </summary>
        /// <param name="message">Message with context.</param>
        public WorkspaceUnavailableException(string message) : base(message)
        {
        }

        /// <summary>
        /// Instantiate the exception with an inner exception.
        /// </summary>
        /// <param name="message">Message with context.</param>
        /// <param name="inner">Inner exception.</param>
        public WorkspaceUnavailableException(string message, Exception inner) : base(message, inner)
        {
        }
    }
}
