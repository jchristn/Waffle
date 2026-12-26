namespace Test.Shared.Core
{
    using System;
    using System.Threading;
    using System.Threading.Tasks;
    using Touchstone.Core;

    /// <summary>
    /// Counts the cases of a run that really ran. Not thread safe; the runner calls it from one place at a time.
    /// </summary>
    internal sealed class RunCounter : ITestResultSink
    {
        /// <summary>
        /// Cases that passed or failed. A skipped case did not run. 0 until the run ends.
        /// </summary>
        internal int Ran { get; private set; } = 0;

        /// <inheritdoc />
        public ValueTask OnRunCompletedAsync(TestRunSummary summary, CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(summary);
            Ran = summary.Passed + summary.Failed;
            return default;
        }
    }
}
