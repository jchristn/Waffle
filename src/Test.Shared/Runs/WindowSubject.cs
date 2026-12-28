namespace Test.Shared.Runs
{
    using System;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Performance;
    using Waffle.Subjects;

    /// <summary>
    /// A subject whose answer about its context window is made by a function that may fail or return null.
    /// </summary>
    public sealed class WindowSubject : ISubject, IContextWindowSource
    {
        private readonly RecordingSubject _Inner = new RecordingSubject();
        private readonly Func<ContextWindowReport?> _Window;
        private int _Asked = 0;

        /// <summary>
        /// Times it was asked for its window.
        /// </summary>
        public int Asked
        {
            get { return Volatile.Read(ref _Asked); }
        }

        /// <summary>
        /// Requests it received.
        /// </summary>
        public int Sent
        {
            get { return _Inner.Received.Count; }
        }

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
        /// <param name="window">Makes the answer. Not null.</param>
        public WindowSubject(Func<ContextWindowReport?> window)
        {
            ArgumentNullException.ThrowIfNull(window);
            _Window = window;
        }

        /// <inheritdoc />
        public Task<ContextWindowReport> DiscoverContextWindowAsync(CancellationToken token)
        {
            Interlocked.Increment(ref _Asked);
            return Task.FromResult(_Window()!);
        }

        /// <inheritdoc />
        public Task<SubjectResponse> SendAsync(SubjectRequest request, CancellationToken token)
        {
            return _Inner.SendAsync(request, token);
        }

        /// <inheritdoc />
        public void Dispose()
        {
            _Inner.Dispose();
        }
    }
}
