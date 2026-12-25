namespace Waffle.Server.Core.Runs
{
    using Waffle.Server.Core.Models;

    /// <summary>
    /// Result of a start request.
    /// </summary>
    public sealed class RunCreated
    {
        /// <summary>
        /// Run.
        /// </summary>
        public Run Run { get; }

        /// <summary>
        /// Whether an earlier request with the same idempotency key created it.
        /// </summary>
        public bool Repeated { get; }

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="run">Run.</param>
        /// <param name="repeated">Whether an earlier request created it.</param>
        public RunCreated(Run run, bool repeated)
        {
            Run = Require.NotNull(run, nameof(run));
            Repeated = repeated;
        }
    }
}
