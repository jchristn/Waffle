namespace Waffle.Runner.Execution
{
    using System;
    using Waffle.Performance;

    /// <summary>
    /// Progress of measurements that is handled in the caller's flow, unlike Progress, which posts it elsewhere. Thread safe
    /// when the handler is.
    /// </summary>
    internal sealed class RunnerMeasureProgress : IProgress<PerformanceProgress>
    {
        private readonly Action<PerformanceProgress> _Handler;

        internal RunnerMeasureProgress(Action<PerformanceProgress> handler)
        {
            ArgumentNullException.ThrowIfNull(handler);
            _Handler = handler;
        }

        public void Report(PerformanceProgress value)
        {
            _Handler(value);
        }
    }
}
