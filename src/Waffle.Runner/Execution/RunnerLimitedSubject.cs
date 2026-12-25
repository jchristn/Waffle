namespace Waffle.Runner.Execution
{
    using System;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Hosting;
    using Waffle.Runner.Protocol;
    using Waffle.Subjects;

    /// <summary>
    /// Takes a place under a limiter for each request of another subject. Only for a caller that does not use the limiter
    /// itself, such as the judge of task packs: the evaluator does, and would take a second place. Thread safe when the
    /// inner subject is.
    /// </summary>
    public class RunnerLimitedSubject : ISubject
    {
        private readonly ISubject _Inner;
        private readonly IConcurrencyLimiter _Limiter;
        private readonly RequestPurposeEnum _Purpose;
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
        /// Instantiate.
        /// </summary>
        /// <param name="inner">Subject. Not null. Disposed with this one.</param>
        /// <param name="limiter">Limiter. Not null.</param>
        /// <param name="purpose">Purpose of the requests.</param>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        /// <exception cref="ArgumentOutOfRangeException">Purpose is unknown.</exception>
        public RunnerLimitedSubject(ISubject inner, IConcurrencyLimiter limiter, RequestPurposeEnum purpose)
        {
            _Inner = RunnerGuard.NotNull(inner, nameof(inner));
            _Limiter = RunnerGuard.NotNull(limiter, nameof(limiter));
            _Purpose = RunnerGuard.Defined(purpose, nameof(purpose));
        }

        /// <inheritdoc />
        public async Task<SubjectResponse> SendAsync(SubjectRequest request, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(request);
            ConcurrencyRequest place = new ConcurrencyRequest { Host = ConcurrencyRequest.HostOf(_Inner.Info.Endpoint, "local"), Purpose = _Purpose, RunId = request.Context?.RunId };
            if (request.Context != null) place.Labels = request.Context.Labels;
            using (await _Limiter.AcquireAsync(place, token).ConfigureAwait(false)) return await _Inner.SendAsync(request, token).ConfigureAwait(false);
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
    }
}
