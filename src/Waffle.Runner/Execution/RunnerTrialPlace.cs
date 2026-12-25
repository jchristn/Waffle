namespace Waffle.Runner.Execution
{
    using System;
    using Waffle.Runner.Protocol;

    /// <summary>
    /// A trial that passed the pause gate. Disposing it ends the trial; a second time has no effect. Thread safe.
    /// </summary>
    internal sealed class RunnerTrialPlace : IDisposable
    {
        private readonly RunnerPauseGate _Gate;
        private readonly RunnerTrialMarker _Trial;

        internal RunnerTrialPlace(RunnerPauseGate gate, RunnerTrialMarker trial)
        {
            _Gate = RunnerGuard.NotNull(gate, nameof(gate));
            _Trial = RunnerGuard.NotNull(trial, nameof(trial));
        }

        public void Dispose()
        {
            _Gate.Leave(_Trial);
        }
    }
}
