namespace Waffle.Subjects
{
    using System;
    using System.Threading;
    using System.Threading.Tasks;

    /// <summary>
    /// The model under test, together with how it is reached. Implementations must be safe for concurrent requests,
    /// because the scheduler runs several trials at once.
    /// </summary>
    public interface ISubject : IDisposable
    {
        /// <summary>
        /// Describes the subject for the report. Never null.
        /// </summary>
        SubjectInfo Info { get; }

        /// <summary>
        /// What the subject can do. Never null.
        /// </summary>
        SubjectCapabilities Capabilities { get; }

        /// <summary>
        /// Send one request (the conversation so far and the tools on offer) and return the reply.
        /// </summary>
        /// <param name="request">Request. Not null.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>The reply.</returns>
        /// <exception cref="ArgumentNullException">Request is null.</exception>
        /// <exception cref="Waffle.Exceptions.SubjectException">The request failed; IsTransient says whether a retry may help.</exception>
        /// <exception cref="OperationCanceledException">Canceled.</exception>
        Task<SubjectResponse> SendAsync(SubjectRequest request, CancellationToken token);
    }
}
