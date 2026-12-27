namespace Waffle.Generators.Code.Sketch
{
    using System;
    using Waffle.Exceptions;

    /// <summary>
    /// Thrown when a sketch program is not valid or does something that Python and JavaScript would not do alike.
    /// </summary>
    public class SketchException : WaffleException
    {
        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="message">Message with context.</param>
        public SketchException(string message) : base(message)
        {
        }

        /// <summary>
        /// Instantiate with an inner exception.
        /// </summary>
        /// <param name="message">Message with context.</param>
        /// <param name="inner">Inner exception.</param>
        public SketchException(string message, Exception inner) : base(message, inner)
        {
        }
    }
}
