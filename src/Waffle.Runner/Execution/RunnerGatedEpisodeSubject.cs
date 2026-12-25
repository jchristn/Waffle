namespace Waffle.Runner.Execution
{
    using System;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Hosting;
    using Waffle.Subjects;

    /// <summary>
    /// A gated subject that also runs harness episodes. Thread safe when the inner subject is.
    /// </summary>
    public class RunnerGatedEpisodeSubject : RunnerGatedSubject, IEpisodeSubject
    {
        private readonly IEpisodeSubject _Episodes;

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="inner">Subject. Not null. Disposed with this one.</param>
        /// <param name="gate">Pause gate. Not null.</param>
        /// <param name="limiter">Limit shared by all runs. Not null.</param>
        /// <param name="purpose">Purpose of the requests.</param>
        /// <param name="runId">Run id. Not null.</param>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        public RunnerGatedEpisodeSubject(IEpisodeSubject inner, RunnerPauseGate gate, IConcurrencyLimiter limiter, RequestPurposeEnum purpose, string runId) : base(inner, gate, limiter, purpose, runId)
        {
            _Episodes = inner;
        }

        /// <inheritdoc />
        public async Task<EpisodeResult> RunEpisodeAsync(EpisodeRequest request, CancellationToken token)
        {
            using (await EnterAsync(token).ConfigureAwait(false)) return await _Episodes.RunEpisodeAsync(request, token).ConfigureAwait(false);
        }
    }
}
