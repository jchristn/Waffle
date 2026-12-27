namespace Waffle.Generators.Code.Steps
{
    using System;
    using Waffle.Exceptions;

    /// <summary>
    /// Thrown when a step program is not valid, fails on a table, or goes over a limit. The message ends up as evidence.
    /// </summary>
    public class StepProgramException : WaffleException
    {
        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="message">Message with context.</param>
        public StepProgramException(string message) : base(message)
        {
        }

        /// <summary>
        /// Instantiate with an inner exception.
        /// </summary>
        /// <param name="message">Message with context.</param>
        /// <param name="inner">Inner exception.</param>
        public StepProgramException(string message, Exception inner) : base(message, inner)
        {
        }
    }
}
