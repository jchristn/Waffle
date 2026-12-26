namespace Waffle.Runner.Execution
{
    using System;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Hosting;
    using Waffle.Runner.Protocol;

    /// <summary>
    /// The limiter of one run: a request waits for the pause gate, then takes one place under the limit that all runs share.
    /// A paused run therefore holds no place. One that asked for a lease for the whole run keeps it while it is paused, and its
    /// trials wait for the gate alone; other requests of the run take no second place then. Thread safe.
    /// </summary>
    public class RunnerGatedLimiter : IConcurrencyLimiter
    {
        private readonly RunnerPauseGate _Gate;
        private readonly IConcurrencyLimiter _Shared;
        private readonly string? _RunId;
        private readonly string? _Group;
        private int _RunLeases = 0;

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="gate">Pause gate of the run. Not null.</param>
        /// <param name="shared">Limit shared by all runs. Not null.</param>
        /// <param name="runId">Run id for the shared limit, or null to keep the one that is asked with.</param>
        /// <param name="group">Whose run it is, or null to keep the group of each request. Runs of one group may be named to each other. Not blank.</param>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        public RunnerGatedLimiter(RunnerPauseGate gate, IConcurrencyLimiter shared, string? runId, string? group = null)
        {
            _Gate = RunnerGuard.NotNull(gate, nameof(gate));
            _Shared = RunnerGuard.NotNull(shared, nameof(shared));
            _RunId = runId;
            if (group != null) ArgumentException.ThrowIfNullOrWhiteSpace(group);
            _Group = group;
        }

        /// <inheritdoc />
        public async Task<IDisposable> AcquireAsync(ConcurrencyRequest request, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(request);
            await _Gate.EnterAsync(token).ConfigureAwait(false);
            if (request.Scope == LimiterScopeEnum.Request && Volatile.Read(ref _RunLeases) > 0) return new ConcurrencyLease(() => { });
            ConcurrencyRequest mine = new ConcurrencyRequest { Host = request.Host, Purpose = request.Purpose, RunId = _RunId ?? request.RunId, Exclusive = request.Exclusive, Scope = request.Scope, Labels = request.Labels, Group = _Group ?? request.Group };
            IDisposable lease = await _Shared.AcquireAsync(mine, token).ConfigureAwait(false);
            if (request.Scope != LimiterScopeEnum.Run) return lease;
            Interlocked.Increment(ref _RunLeases);
            return new RunnerRunLease(_Gate, lease, () => Interlocked.Decrement(ref _RunLeases));
        }
    }
}
