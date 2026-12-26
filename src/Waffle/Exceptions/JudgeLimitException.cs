namespace Waffle.Exceptions
{
    using System;

    /// <summary>
    /// A limit of the run left no room for a request to the judge, so it was not sent. It is a cancellation, because the answer
    /// got no verdict: the trial has no score and runs again when the run is resumed with a higher limit.
    /// </summary>
    public class JudgeLimitException : OperationCanceledException
    {
        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="message">Message. Not null.</param>
        /// <exception cref="ArgumentNullException">Message is null.</exception>
        public JudgeLimitException(string message) : base(Guard.NotNull(message, nameof(message)))
        {
        }
    }
}
