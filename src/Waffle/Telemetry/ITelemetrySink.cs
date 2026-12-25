namespace Waffle.Telemetry
{
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;

    /// <summary>
    /// Receives telemetry records. The recorder calls a sink from one background task, one call at a time, never from code
    /// that is being timed. A call that throws is repeated with the same batch object, and a sink that keeps failing costs
    /// records but never stops a run. The recorder does not dispose the sink.
    /// </summary>
    public interface ITelemetrySink
    {
        /// <summary>
        /// Store records. They are complete, without secret values, and in the order of their sequence numbers.
        /// </summary>
        /// <param name="records">Records. They must not be changed.</param>
        /// <param name="token">Cancellation token, canceled when the run stops waiting for the sink.</param>
        /// <returns>Task.</returns>
        Task WriteAsync(IReadOnlyList<TelemetryRecord> records, CancellationToken token);

        /// <summary>
        /// Called once, after the last record of the run was written.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        Task CompleteAsync(CancellationToken token);
    }
}
