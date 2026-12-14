namespace Test.Shared.Cli
{
    using System;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Cases;
    using Waffle.Exceptions;
    using Waffle.Subjects;

    /// <summary>
    /// In-memory subject for CLI tests: answers every request with a fixed text, can fail every Nth request, and can
    /// cancel a token after a number of requests. Thread safe.
    /// </summary>
    public class EchoSubject : ISubject
    {
        private int _Calls = 0;

        /// <inheritdoc />
        public SubjectInfo Info { get; } = new SubjectInfo();

        /// <inheritdoc />
        public SubjectCapabilities Capabilities { get; } = new SubjectCapabilities { MultiTurn = true, SimulatedTools = false, TokenUsage = true };

        /// <summary>
        /// Text returned for every request.
        /// </summary>
        public string Reply { get; set; } = "ready";

        /// <summary>
        /// When above 0, every Nth request throws a non-transient SubjectException.
        /// </summary>
        public int FailEvery { get; set; } = 0;

        /// <summary>
        /// When set, canceled after CancelAfter requests.
        /// </summary>
        public CancellationTokenSource? CancelSource { get; set; } = null;

        /// <summary>
        /// Requests after which CancelSource is canceled.
        /// </summary>
        public int CancelAfter { get; set; } = 0;

        /// <summary>
        /// Requests received.
        /// </summary>
        public int Calls
        {
            get { return Volatile.Read(ref _Calls); }
        }

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="model">Model name reported.</param>
        public EchoSubject(string model)
        {
            Info.Access = AccessKindEnum.Custom;
            Info.Model = model;
            Info.ServedModel = model;
        }

        /// <inheritdoc />
        public Task<SubjectResponse> SendAsync(SubjectRequest request, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(request);
            token.ThrowIfCancellationRequested();
            int n = Interlocked.Increment(ref _Calls);
            if (CancelSource != null && n >= CancelAfter) CancelSource.Cancel();
            if (FailEvery > 0 && n % FailEvery == 0) throw new SubjectException("Stub failure on request " + n + ".", 500, false);
            string last = request.Messages.Count > 0 ? request.Messages.Last().Content : "";
            SubjectResponse response = new SubjectResponse
            {
                Content = Reply,
                ServedModel = Info.Model,
                Usage = new TokenUsage { InputTokens = Math.Max(1, last.Length / 4), OutputTokens = 2 }
            };
            return Task.FromResult(response);
        }

        /// <inheritdoc />
        public void Dispose()
        {
        }
    }
}
