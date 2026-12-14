namespace Waffle.Subjects
{
    using System;
    using System.Threading;
    using System.Threading.Tasks;

    /// <summary>
    /// A subject that runs agent episodes with real tools in a sandbox folder (agent harnesses).
    /// </summary>
    public interface IEpisodeSubject : ISubject
    {
        /// <summary>
        /// Run one agent episode in the sandbox named by the request.
        /// </summary>
        /// <param name="request">Episode request. Not null.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>The episode result.</returns>
        /// <exception cref="ArgumentNullException">Request is null.</exception>
        /// <exception cref="Waffle.Exceptions.SubjectException">The harness could not be run or timed out.</exception>
        /// <exception cref="OperationCanceledException">Canceled.</exception>
        Task<EpisodeResult> RunEpisodeAsync(EpisodeRequest request, CancellationToken token);
    }
}
