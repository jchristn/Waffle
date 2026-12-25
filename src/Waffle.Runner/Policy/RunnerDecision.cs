namespace Waffle.Runner.Policy
{
    using System;
    using Waffle.Runner.Protocol;

    /// <summary>
    /// Whether the runner does something, and why not. Immutable.
    /// </summary>
    public class RunnerDecision
    {
        /// <summary>
        /// The answer yes.
        /// </summary>
        public static RunnerDecision Allow { get; } = new RunnerDecision(null, null, null, false);

        /// <summary>
        /// Whether the work is allowed.
        /// </summary>
        public bool Allowed
        {
            get { return Code == null; }
        }

        /// <summary>
        /// Error code of a refusal, or null.
        /// </summary>
        public string? Code { get; }

        /// <summary>
        /// Reason for a refusal, or null.
        /// </summary>
        public string? Reason { get; }

        /// <summary>
        /// Command that would allow the work, or null.
        /// </summary>
        public string? Remedy { get; }

        /// <summary>
        /// Whether the same request can succeed later without a change by a person.
        /// </summary>
        public bool Retryable { get; }

        private RunnerDecision(string? code, string? reason, string? remedy, bool retryable)
        {
            Code = code;
            Reason = reason;
            Remedy = remedy;
            Retryable = retryable;
        }

        /// <summary>
        /// A refusal.
        /// </summary>
        /// <param name="code">Error code. Not empty.</param>
        /// <param name="reason">Reason. Not empty.</param>
        /// <param name="remedy">Command that would allow the work, or null.</param>
        /// <param name="retryable">Whether to try again later.</param>
        /// <returns>The refusal.</returns>
        /// <exception cref="ArgumentException">Code or reason is empty.</exception>
        public static RunnerDecision Refuse(string code, string reason, string? remedy = null, bool retryable = false)
        {
            return new RunnerDecision(RunnerGuard.Text(code, 64, nameof(code)), RunnerGuard.Text(reason, 65536, nameof(reason)), remedy, retryable);
        }
    }
}
