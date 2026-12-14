namespace Test.Shared.Core
{
    using System;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Subjects;

    /// <summary>
    /// An in-memory subject whose replies come from a delegate.
    /// </summary>
    public sealed class ScriptedSubject : ISubject
    {
        private readonly Func<SubjectRequest, SubjectResponse> _Reply;
        private int _Requests = 0;

        /// <inheritdoc />
        public SubjectInfo Info { get; } = new SubjectInfo { Access = AccessKindEnum.Custom, Model = "scripted", Tools = "native" };

        /// <inheritdoc />
        public SubjectCapabilities Capabilities { get; } = new SubjectCapabilities { MultiTurn = true, SimulatedTools = true, TokenUsage = true };

        /// <summary>
        /// Requests received.
        /// </summary>
        public int Requests
        {
            get { return Volatile.Read(ref _Requests); }
        }

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="reply">Reply function.</param>
        public ScriptedSubject(Func<SubjectRequest, SubjectResponse> reply)
        {
            _Reply = reply;
        }

        /// <inheritdoc />
        public Task<SubjectResponse> SendAsync(SubjectRequest request, CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            Interlocked.Increment(ref _Requests);
            return Task.FromResult(_Reply(request));
        }

        /// <inheritdoc />
        public void Dispose()
        {
        }
    }
}
