namespace Test.Shared.Packs
{
    using System;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Subjects;

    /// <summary>
    /// An agent whose work is a delegate. Counts how many run at once.
    /// </summary>
    public sealed class FakeAgent : IEpisodeSubject
    {
        private readonly Func<EpisodeRequest, int, CancellationToken, Task<string>> _Work;
        private int _Calls = 0;
        private int _Running = 0;
        private int _MostRunning = 0;

        /// <inheritdoc />
        public SubjectInfo Info { get; } = new SubjectInfo { Model = "fake-agent" };

        /// <inheritdoc />
        public SubjectCapabilities Capabilities { get; } = new SubjectCapabilities();

        /// <summary>
        /// Usage to report, or null.
        /// </summary>
        public TokenUsage? Usage { get; set; }

        /// <summary>
        /// Episodes started.
        /// </summary>
        public int Calls
        {
            get { return Volatile.Read(ref _Calls); }
        }

        /// <summary>
        /// Most episodes that ran at once.
        /// </summary>
        public int MostRunning
        {
            get { return Volatile.Read(ref _MostRunning); }
        }

        /// <summary>
        /// Create an agent.
        /// </summary>
        /// <param name="work">Gets the request, the number of the call from 1 and the token; returns the final message.</param>
        public FakeAgent(Func<EpisodeRequest, int, CancellationToken, Task<string>> work)
        {
            ArgumentNullException.ThrowIfNull(work);
            _Work = work;
        }

        /// <inheritdoc />
        public async Task<EpisodeResult> RunEpisodeAsync(EpisodeRequest request, CancellationToken token)
        {
            int call = Interlocked.Increment(ref _Calls);
            int running = Interlocked.Increment(ref _Running);
            int most;
            while (running > (most = Volatile.Read(ref _MostRunning)) && Interlocked.CompareExchange(ref _MostRunning, running, most) != most)
            {
            }
            try
            {
                return new EpisodeResult { FinalMessage = await _Work(request, call, token).ConfigureAwait(false), Usage = Usage };
            }
            finally
            {
                Interlocked.Decrement(ref _Running);
            }
        }

        /// <inheritdoc />
        public Task<SubjectResponse> SendAsync(SubjectRequest request, CancellationToken token)
        {
            throw new NotSupportedException();
        }

        /// <inheritdoc />
        public void Dispose()
        {
        }
    }
}
