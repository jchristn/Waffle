namespace Waffle.Benchmarks.Tasks
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;

    /// <summary>
    /// Prompts and scoring of one benchmark.
    /// </summary>
    internal interface IBenchmarkTask
    {
        /// <summary>
        /// Read the items, in the order of the data set.
        /// </summary>
        /// <param name="read">Reads a file of the benchmark by name.</param>
        /// <param name="shots">Worked examples before each question.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Items.</returns>
        Task<List<BenchmarkItem>> LoadAsync(Func<string, CancellationToken, Task<byte[]>> read, int shots, CancellationToken token);

        /// <summary>
        /// Score a reply. Sets what was found in it, and whether it is correct.
        /// </summary>
        /// <param name="item">Item.</param>
        /// <param name="response">Reply.</param>
        /// <param name="result">Where the score goes.</param>
        void Score(BenchmarkItem item, string response, BenchmarkItemResult result);

        /// <summary>
        /// The metrics of scored items, the primary one first.
        /// </summary>
        /// <param name="items">Items with a reply.</param>
        /// <returns>Metrics.</returns>
        List<BenchmarkMetric> Metrics(IReadOnlyList<BenchmarkItemResult> items);
    }
}
