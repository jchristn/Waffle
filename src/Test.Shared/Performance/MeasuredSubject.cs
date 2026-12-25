namespace Test.Shared.Performance
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Performance;
    using Waffle.Subjects;

    /// <summary>
    /// A subject whose measurements are given by the test, so statistics can be checked exactly. Thread safe.
    /// </summary>
    public sealed class MeasuredSubject : ISubject, IContextWindowSource
    {
        private readonly Func<int, SubjectRequest, CancellationToken, Task<SubjectResponse>> _Reply;
        private readonly object _Lock = new object();
        private readonly List<SubjectRequest> _Requests = new List<SubjectRequest>();
        private int _Discoveries = 0;

        /// <inheritdoc />
        public SubjectInfo Info { get; } = new SubjectInfo { Access = AccessKindEnum.Custom, Model = "measured" };

        /// <inheritdoc />
        public SubjectCapabilities Capabilities { get; } = new SubjectCapabilities();

        /// <summary>
        /// Context report for the zero-based number of the question, or null for none.
        /// </summary>
        public Func<int, ContextWindowReport>? Context { get; set; }

        /// <summary>
        /// Requests received so far (a copy).
        /// </summary>
        public List<SubjectRequest> Requests
        {
            get { lock (_Lock) return new List<SubjectRequest>(_Requests); }
        }

        /// <summary>
        /// Prompts received so far.
        /// </summary>
        public List<string> Prompts
        {
            get { return Requests.Select(r => r.Messages[0].Content).ToList(); }
        }

        /// <summary>
        /// How often the context size was asked for.
        /// </summary>
        public int Discoveries
        {
            get { return Volatile.Read(ref _Discoveries); }
        }

        /// <summary>
        /// Answer at once.
        /// </summary>
        /// <param name="reply">Response for the zero-based request number. Not null. It may throw.</param>
        public MeasuredSubject(Func<int, SubjectResponse> reply)
        {
            ArgumentNullException.ThrowIfNull(reply);
            _Reply = (n, r, t) => Task.FromResult(reply(n));
        }

        /// <summary>
        /// Answer asynchronously.
        /// </summary>
        /// <param name="reply">Response for the zero-based request number. Not null.</param>
        public MeasuredSubject(Func<int, SubjectRequest, CancellationToken, Task<SubjectResponse>> reply)
        {
            ArgumentNullException.ThrowIfNull(reply);
            _Reply = reply;
        }

        /// <summary>
        /// A streamed response of 101 output tokens.
        /// </summary>
        /// <param name="firstMs">First output.</param>
        /// <param name="lastMs">Last output.</param>
        /// <returns>Response.</returns>
        public static SubjectResponse Reply(double firstMs, double lastMs)
        {
            return new SubjectResponse
            {
                Content = "Once upon a time",
                ServedModel = "measured-1",
                Usage = new TokenUsage { InputTokens = 4000, OutputTokens = 101 },
                Exchange = new SubjectExchange { StreamRequested = true, Streamed = true, StatusCode = 200, HeadersMs = firstMs / 4, FirstByteMs = firstMs / 2, FirstTextMs = firstMs, FirstOutputMs = firstMs, LastOutputMs = lastMs, TotalMs = lastMs + 10, OutputParts = 10 }
            };
        }

        /// <inheritdoc />
        public Task<SubjectResponse> SendAsync(SubjectRequest request, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(request);
            token.ThrowIfCancellationRequested();
            int n;
            lock (_Lock)
            {
                n = _Requests.Count;
                _Requests.Add(request);
            }
            return _Reply(n, request, token);
        }

        /// <inheritdoc />
        public Task<ContextWindowReport> DiscoverContextWindowAsync(CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            int n = Interlocked.Increment(ref _Discoveries) - 1;
            return Task.FromResult(Context == null ? new ContextWindowReport { Reason = "nothing to report" } : Context(n));
        }

        /// <inheritdoc />
        public void Dispose()
        {
        }
    }
}
