namespace Waffle.Runner.Execution
{
    using System;
    using Waffle.Packs;
    using Waffle.Runner.Protocol;

    /// <summary>
    /// Finished trials of task packs, handled before the next one starts, unlike Progress, which posts them elsewhere. Thread
    /// safe when the handler is.
    /// </summary>
    internal sealed class RunnerPackProgress : IProgress<TaskResult>
    {
        private readonly Action<TaskResult> _Handler;

        internal RunnerPackProgress(Action<TaskResult> handler)
        {
            _Handler = RunnerGuard.NotNull(handler, nameof(handler));
        }

        public void Report(TaskResult value)
        {
            _Handler(value);
        }
    }
}
