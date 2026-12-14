namespace Waffle.Exceptions
{
    using System;

    /// <summary>
    /// Thrown when a request, option or setting is invalid.
    /// </summary>
    public class WaffleConfigurationException : WaffleException
    {
        /// <summary>
        /// Instantiate the exception.
        /// </summary>
        /// <param name="message">Message with context.</param>
        public WaffleConfigurationException(string message) : base(message)
        {
        }

        /// <summary>
        /// Instantiate the exception with an inner exception.
        /// </summary>
        /// <param name="message">Message with context.</param>
        /// <param name="inner">Inner exception.</param>
        public WaffleConfigurationException(string message, Exception inner) : base(message, inner)
        {
        }
    }
}
