namespace Waffle.Generators.Code.Script
{
    using System;

    /// <summary>
    /// A script cannot be read or its run failed: it uses something outside the language, made a mistake, or reached a
    /// limit.
    /// </summary>
    public class ScriptException : Exception
    {
        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="message">What went wrong. Not null.</param>
        public ScriptException(string message) : base(message ?? throw new ArgumentNullException(nameof(message)))
        {
        }

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="message">What went wrong. Not null.</param>
        /// <param name="inner">Cause. Not null.</param>
        public ScriptException(string message, Exception inner) : base(message ?? throw new ArgumentNullException(nameof(message)), inner ?? throw new ArgumentNullException(nameof(inner)))
        {
        }
    }
}
