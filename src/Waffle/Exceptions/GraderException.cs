namespace Waffle.Exceptions
{
    using System;

    /// <summary>
    /// Thrown when a grader cannot run, for example an unknown checker name.
    /// </summary>
    public class GraderException : WaffleException
    {
        /// <summary>
        /// Instantiate the exception.
        /// </summary>
        /// <param name="message">Message with context.</param>
        public GraderException(string message) : base(message)
        {
        }

        /// <summary>
        /// Instantiate the exception with an inner exception.
        /// </summary>
        /// <param name="message">Message with context.</param>
        /// <param name="inner">Inner exception.</param>
        public GraderException(string message, Exception inner) : base(message, inner)
        {
        }
    }
}
