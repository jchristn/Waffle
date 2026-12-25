namespace Test.Shared.Performance
{
    using System;
    using Waffle.Performance;

    /// <summary>
    /// Calls a handler on the reporting thread, so a test sees every report in order.
    /// </summary>
    public sealed class SyncPerformanceProgress : IProgress<PerformanceProgress>
    {
        private readonly Action<PerformanceProgress> _Handler;

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="handler">Handler. Not null.</param>
        public SyncPerformanceProgress(Action<PerformanceProgress> handler)
        {
            ArgumentNullException.ThrowIfNull(handler);
            _Handler = handler;
        }

        /// <inheritdoc />
        public void Report(PerformanceProgress value)
        {
            _Handler(value);
        }
    }
}
