namespace Waffle.Runner.Link
{
    using System;
    using Waffle.Runner.Protocol;

    /// <summary>
    /// How long to wait before the next connection. A dropped link heals on its own, so the wait is short. A refusal needs
    /// a person, so the wait doubles with each refusal in a row. Not thread safe: the link loop owns it.
    /// </summary>
    public class RunnerReconnectPolicy
    {
        private readonly RunnerTimings _Timings;

        /// <summary>
        /// Refusals since the last link that was open, dropped or could not be made.
        /// </summary>
        public int ConsecutiveRefusals { get; private set; } = 0;

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="timings">Timings. Not null.</param>
        /// <exception cref="ArgumentNullException">Timings is null.</exception>
        public RunnerReconnectPolicy(RunnerTimings timings)
        {
            _Timings = RunnerGuard.NotNull(timings, nameof(timings));
        }

        /// <summary>
        /// Forget earlier refusals, because the link opened.
        /// </summary>
        public void Opened()
        {
            ConsecutiveRefusals = 0;
        }

        /// <summary>
        /// The wait after a link that dropped or could not be made. Forgets earlier refusals.
        /// </summary>
        /// <returns>The wait.</returns>
        public TimeSpan AfterDrop()
        {
            ConsecutiveRefusals = 0;
            return _Timings.DropDelay;
        }

        /// <summary>
        /// The wait after a refusal.
        /// </summary>
        /// <returns>The wait.</returns>
        public TimeSpan AfterRefusal()
        {
            TimeSpan delay = _Timings.FirstRefusalDelay;
            for (int i = 0; i < ConsecutiveRefusals && delay < _Timings.LongestRefusalDelay; i++) delay += delay;
            if (ConsecutiveRefusals < Int32.MaxValue) ConsecutiveRefusals++;
            return delay < _Timings.LongestRefusalDelay ? delay : _Timings.LongestRefusalDelay;
        }
    }
}
