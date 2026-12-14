namespace Waffle.Exceptions
{
    using System;

    /// <summary>
    /// Thrown when a harness sandbox cannot be created, read or deleted.
    /// </summary>
    public class SandboxException : WaffleException
    {
        /// <summary>
        /// Instantiate the exception.
        /// </summary>
        /// <param name="message">Message with context.</param>
        public SandboxException(string message) : base(message)
        {
        }

        /// <summary>
        /// Instantiate the exception with an inner exception.
        /// </summary>
        /// <param name="message">Message with context.</param>
        /// <param name="inner">Inner exception.</param>
        public SandboxException(string message, Exception inner) : base(message, inner)
        {
        }
    }
}
