namespace Waffle.Exceptions
{
    using System;

    /// <summary>
    /// Base type for every exception Waffle throws.
    /// </summary>
    public class WaffleException : Exception
    {
        /// <summary>
        /// Instantiate the exception.
        /// </summary>
        /// <param name="message">Message with context.</param>
        public WaffleException(string message) : base(Guard.NotNull(message, nameof(message)))
        {
        }

        /// <summary>
        /// Instantiate the exception with an inner exception.
        /// </summary>
        /// <param name="message">Message with context.</param>
        /// <param name="inner">Inner exception.</param>
        public WaffleException(string message, Exception inner) : base(Guard.NotNull(message, nameof(message)), Guard.NotNull(inner, nameof(inner)))
        {
        }
    }
}
