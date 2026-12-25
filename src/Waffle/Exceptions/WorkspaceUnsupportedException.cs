namespace Waffle.Exceptions
{
    using System;

    /// <summary>
    /// Thrown by a workspace for something that it can never do, for example return the bytes of a file when its connection
    /// carries only text, or set environment variables for a command. A task that needs it is couldNotRun and never the
    /// subject's failure.
    /// </summary>
    public class WorkspaceUnsupportedException : SandboxException
    {
        /// <summary>
        /// Instantiate the exception.
        /// </summary>
        /// <param name="message">What the workspace cannot do, and with which file.</param>
        public WorkspaceUnsupportedException(string message) : base(message)
        {
        }

        /// <summary>
        /// Instantiate the exception with an inner exception.
        /// </summary>
        /// <param name="message">What the workspace cannot do, and with which file.</param>
        /// <param name="inner">Inner exception.</param>
        public WorkspaceUnsupportedException(string message, Exception inner) : base(message, inner)
        {
        }
    }
}
