namespace Waffle.Runner.Execution
{
    using System;
    using Waffle.Runner.Protocol;

    /// <summary>
    /// Progress that is handled in the caller's flow, unlike Progress, which posts it elsewhere. Thread safe when the
    /// handler is.
    /// </summary>
    internal sealed class RunnerProgress : IProgress<EvaluationProgress>
    {
        private readonly Action<EvaluationProgress> _Handler;

        internal RunnerProgress(Action<EvaluationProgress> handler)
        {
            _Handler = RunnerGuard.NotNull(handler, nameof(handler));
        }

        public void Report(EvaluationProgress value)
        {
            _Handler(value);
        }
    }
}
