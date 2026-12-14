namespace Waffle.Exceptions
{
    using System;

    /// <summary>
    /// Thrown when the judge cannot produce a verdict.
    /// </summary>
    public class JudgeException : WaffleException
    {
        /// <summary>
        /// Instantiate the exception.
        /// </summary>
        /// <param name="message">Message with context.</param>
        public JudgeException(string message) : base(message)
        {
        }

        /// <summary>
        /// Instantiate the exception with an inner exception.
        /// </summary>
        /// <param name="message">Message with context.</param>
        /// <param name="inner">Inner exception.</param>
        public JudgeException(string message, Exception inner) : base(message, inner)
        {
        }
    }
}
