namespace Waffle.Exceptions
{
    using System;

    /// <summary>
    /// Thrown when a suite file fails validation.
    /// </summary>
    public class SuiteValidationException : WaffleException
    {
        /// <summary>
        /// Instantiate the exception.
        /// </summary>
        /// <param name="message">Message with context.</param>
        public SuiteValidationException(string message) : base(message)
        {
        }

        /// <summary>
        /// Instantiate the exception with an inner exception.
        /// </summary>
        /// <param name="message">Message with context.</param>
        /// <param name="inner">Inner exception.</param>
        public SuiteValidationException(string message, Exception inner) : base(message, inner)
        {
        }
    }
}
