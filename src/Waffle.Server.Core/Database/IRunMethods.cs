namespace Waffle.Server.Core.Database
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Models;

    /// <summary>
    /// Storage of runs.
    /// </summary>
    public interface IRunMethods : IEntityMethods<Run>
    {
        /// <summary>
        /// Read the run that was started with an idempotency key.
        /// </summary>
        /// <param name="tenantId">Tenant.</param>
        /// <param name="key">Key.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Run or null.</returns>
        Task<Run?> ReadByIdempotencyKeyAsync(string tenantId, string key, CancellationToken token = default);

        /// <summary>
        /// Read the run a report was imported into.
        /// </summary>
        /// <param name="tenantId">Tenant.</param>
        /// <param name="reportHash">SHA-256 of the report.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Run or null.</returns>
        Task<Run?> ReadByReportHashAsync(string tenantId, string reportHash, CancellationToken token = default);

        /// <summary>
        /// Every run in one of the given states, oldest first, at most 1,000.
        /// </summary>
        /// <param name="states">States.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Runs.</returns>
        Task<List<Run>> ReadByStatesAsync(IReadOnlyCollection<RunStateEnum> states, CancellationToken token = default);

        /// <summary>
        /// Count runs in the given states.
        /// </summary>
        /// <param name="scope">Tenants to look in.</param>
        /// <param name="states">States.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Count.</returns>
        Task<long> CountAsync(TenantScope scope, IReadOnlyCollection<RunStateEnum> states, CancellationToken token = default);

        /// <summary>
        /// Change the state when the run is in one of the expected states. Only one of several callers wins.
        /// </summary>
        /// <param name="id">Run.</param>
        /// <param name="from">Expected states.</param>
        /// <param name="to">New state.</param>
        /// <param name="newEpoch">Whether to start a new execution attempt, which refuses late results of the old one.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>The run after the change, or null when it was in another state.</returns>
        Task<Run?> TransitionAsync(string id, IReadOnlyCollection<RunStateEnum> from, RunStateEnum to, bool newEpoch = false, CancellationToken token = default);

        /// <summary>
        /// Change only the name and labels of a run, so an active executor cannot undo it.
        /// </summary>
        /// <param name="run">Run with the new values.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>False when the run no longer exists.</returns>
        Task<bool> UpdateDetailsAsync(Run run, CancellationToken token = default);

        /// <summary>
        /// Store the counters of a run that is in progress. Nothing changes when it was started again or is no longer in progress.
        /// </summary>
        /// <param name="run">Run with its counters of this moment.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>False when nothing was changed.</returns>
        Task<bool> UpdateCountersAsync(Run run, CancellationToken token = default);

        /// <summary>
        /// Pin or unpin a run.
        /// </summary>
        /// <param name="id">Run.</param>
        /// <param name="pinned">Whether to pin it.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>False when the run no longer exists.</returns>
        Task<bool> SetPinnedAsync(string id, bool pinned, CancellationToken token = default);

        /// <summary>
        /// Ended runs that are not pinned, still have content and ended before a time, at most 1,000.
        /// </summary>
        /// <param name="utc">Time.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Runs.</returns>
        Task<List<Run>> ReadContentExpiredAsync(DateTime utc, CancellationToken token = default);

        /// <summary>
        /// Delete detailed telemetry of runs that ended before a time. Results and scores stay.
        /// </summary>
        /// <param name="utc">Time.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Rows deleted.</returns>
        Task<long> DeleteTelemetryAsync(DateTime utc, CancellationToken token = default);

        /// <summary>
        /// Release the captured content of a run that ended, with its journal, and mark it as expired. Its report without
        /// conversations stays.
        /// </summary>
        /// <param name="id">Run.</param>
        /// <param name="utc">Time of the expiry.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>True unless the run was pinned, continued or deleted meanwhile.</returns>
        Task<bool> ExpireContentAsync(string id, DateTime utc, CancellationToken token = default);

        /// <summary>
        /// Delete a run with everything that belongs to it.
        /// </summary>
        /// <param name="id">Run.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>False when it is pinned, has not ended, is the run of a baseline or does not exist.</returns>
        Task<bool> DeleteEndedAsync(string id, CancellationToken token = default);

        /// <summary>
        /// Replace the fields of a run that its execution fills in. Name, labels, pin, state and attempt stay as they are.
        /// </summary>
        /// <param name="run">Run.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>False when it does not exist.</returns>
        Task<bool> UpdateResultAsync(Run run, CancellationToken token = default);

        /// <summary>
        /// Set <see cref="Run.TokensPerSecond"/> of the runs that have ended, from the time their steps took. Other runs get none.
        /// </summary>
        /// <param name="runs">Runs. They are changed. An entry that is null is skipped.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        Task AddRatesAsync(IReadOnlyCollection<Run> runs, CancellationToken token = default);
    }
}
