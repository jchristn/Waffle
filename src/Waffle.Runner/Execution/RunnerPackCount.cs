namespace Waffle.Runner.Execution
{
    using Waffle.Runner.Protocol;

    /// <summary>
    /// How far the packs step of a run is. Thread safe (never changes).
    /// </summary>
    public sealed class RunnerPackCount
    {
        /// <summary>
        /// Trials planned. Minimum 0.
        /// </summary>
        public int Planned { get; }

        /// <summary>
        /// Trials finished, those of earlier attempts included. Minimum 0.
        /// </summary>
        public int Completed { get; }

        /// <summary>
        /// Trials that passed. Minimum 0.
        /// </summary>
        public int Passed { get; }

        /// <summary>
        /// Create.
        /// </summary>
        /// <param name="planned">Trials planned. A negative value becomes 0.</param>
        /// <param name="completed">Trials finished. A negative value becomes 0.</param>
        /// <param name="passed">Trials that passed. A negative value becomes 0.</param>
        public RunnerPackCount(int planned, int completed, int passed)
        {
            Planned = RunnerGuard.Count(planned);
            Completed = RunnerGuard.Count(completed);
            Passed = RunnerGuard.Count(passed);
        }
    }
}
