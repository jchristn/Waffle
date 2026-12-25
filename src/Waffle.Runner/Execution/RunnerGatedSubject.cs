namespace Waffle.Runner.Execution
{
    using System;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Hosting;
    using Waffle.Runner.Protocol;
    using Waffle.Subjects;

    /// <summary>
    /// Holds back requests of another subject while its run is paused or the computer has too many requests open. Thread
    /// safe when the inner subject is.
    /// </summary>
    public class RunnerGatedSubject : ISubject
    {
        private readonly ISubject _Inner;
        private readonly RunnerPauseGate _Gate;
        private readonly IConcurrencyLimiter _Limiter;
        private readonly RequestPurposeEnum _Purpose;
        private readonly string _RunId;
        private bool _Disposed = false;

        /// <inheritdoc />
        public SubjectInfo Info
        {
            get { return _Inner.Info; }
        }

        /// <inheritdoc />
        public SubjectCapabilities Capabilities
        {
            get { return _Inner.Capabilities; }
        }

        /// <summary>
        /// Instantiate. Use Wrap, which keeps the episode ability of a harness.
        /// </summary>
        /// <param name="inner">Subject. Not null. Disposed with this one.</param>
        /// <param name="gate">Pause gate. Not null.</param>
        /// <param name="limiter">Limit shared by all runs. Not null.</param>
        /// <param name="purpose">Purpose of the requests.</param>
        /// <param name="runId">Run id. Not null.</param>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        /// <exception cref="ArgumentOutOfRangeException">Purpose is unknown.</exception>
        public RunnerGatedSubject(ISubject inner, RunnerPauseGate gate, IConcurrencyLimiter limiter, RequestPurposeEnum purpose, string runId)
        {
            _Inner = RunnerGuard.NotNull(inner, nameof(inner));
            _Gate = RunnerGuard.NotNull(gate, nameof(gate));
            _Limiter = RunnerGuard.NotNull(limiter, nameof(limiter));
            _Purpose = RunnerGuard.Defined(purpose, nameof(purpose));
            _RunId = RunnerGuard.NotNull(runId, nameof(runId));
        }

        /// <summary>
        /// Wrap a subject. A subject that runs episodes gives a wrapper that does too.
        /// </summary>
        /// <param name="inner">Subject. Not null.</param>
        /// <param name="gate">Pause gate. Not null.</param>
        /// <param name="limiter">Limit shared by all runs. Not null.</param>
        /// <param name="purpose">Purpose of the requests.</param>
        /// <param name="runId">Run id. Not null.</param>
        /// <returns>The wrapper.</returns>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        public static RunnerGatedSubject Wrap(ISubject inner, RunnerPauseGate gate, IConcurrencyLimiter limiter, RequestPurposeEnum purpose, string runId)
        {
            return inner is IEpisodeSubject episodes ? new RunnerGatedEpisodeSubject(episodes, gate, limiter, purpose, runId) : new RunnerGatedSubject(inner, gate, limiter, purpose, runId);
        }

        /// <inheritdoc />
        public async Task<SubjectResponse> SendAsync(SubjectRequest request, CancellationToken token)
        {
            using (await EnterAsync(token).ConfigureAwait(false)) return await _Inner.SendAsync(request, token).ConfigureAwait(false);
        }

        /// <summary>
        /// Dispose the inner subject.
        /// </summary>
        public void Dispose()
        {
            Dispose(true);
            GC.SuppressFinalize(this);
        }

        /// <summary>
        /// Dispose the inner subject.
        /// </summary>
        /// <param name="disposing">Whether called from Dispose.</param>
        protected virtual void Dispose(bool disposing)
        {
            if (_Disposed) return;
            _Disposed = true;
            if (disposing) _Inner.Dispose();
        }

        /// <summary>
        /// Wait for the pause gate, then for a place under the shared limit.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>The place. Dispose it when the request is done.</returns>
        protected async Task<IDisposable> EnterAsync(CancellationToken token)
        {
            await _Gate.EnterAsync(token).ConfigureAwait(false);
            return await _Limiter.AcquireAsync(new ConcurrencyRequest { Host = ConcurrencyRequest.HostOf(_Inner.Info.Endpoint, "local"), Purpose = _Purpose, RunId = _RunId }, token).ConfigureAwait(false);
        }
    }
}
