namespace Waffle.Runner.Protocol
{
    using System;
    using Waffle.Exceptions;

    /// <summary>
    /// A message or answer that breaks the runner protocol.
    /// </summary>
    public class RunnerProtocolException : WaffleException
    {
        /// <summary>
        /// Error code, one of RunnerErrorCodes or a code of a newer server.
        /// </summary>
        public string Code { get; }

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="code">Error code. Not empty.</param>
        /// <param name="message">Message.</param>
        /// <exception cref="ArgumentException">Code is empty.</exception>
        public RunnerProtocolException(string code, string message) : base(message)
        {
            Code = RunnerGuard.Text(code, 64, nameof(code));
        }

        /// <summary>
        /// Instantiate with the cause.
        /// </summary>
        /// <param name="code">Error code. Not empty.</param>
        /// <param name="message">Message.</param>
        /// <param name="inner">Cause.</param>
        /// <exception cref="ArgumentException">Code is empty.</exception>
        public RunnerProtocolException(string code, string message, Exception inner) : base(message, inner)
        {
            Code = RunnerGuard.Text(code, 64, nameof(code));
        }
    }
}
