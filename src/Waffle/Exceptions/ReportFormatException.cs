namespace Waffle.Exceptions
{
    using System;

    /// <summary>
    /// Thrown when a report file cannot be read or does not match the report schema.
    /// </summary>
    public class ReportFormatException : WaffleException
    {
        /// <summary>
        /// Instantiate the exception.
        /// </summary>
        /// <param name="message">Message with context.</param>
        public ReportFormatException(string message) : base(message)
        {
        }

        /// <summary>
        /// Instantiate the exception with an inner exception.
        /// </summary>
        /// <param name="message">Message with context.</param>
        /// <param name="inner">Inner exception.</param>
        public ReportFormatException(string message, Exception inner) : base(message, inner)
        {
        }
    }
}
