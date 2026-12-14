namespace Test.Shared.Core
{
    using System;

    /// <summary>
    /// An IProgress that calls its handler synchronously (Progress&lt;T&gt; posts asynchronously).
    /// </summary>
    public sealed class SyncProgress : IProgress<Waffle.EvaluationProgress>
    {
        private readonly Action<Waffle.EvaluationProgress> _Handler;

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="handler">Handler.</param>
        public SyncProgress(Action<Waffle.EvaluationProgress> handler)
        {
            _Handler = handler;
        }

        /// <inheritdoc />
        public void Report(Waffle.EvaluationProgress value)
        {
            _Handler(value);
        }
    }
}
