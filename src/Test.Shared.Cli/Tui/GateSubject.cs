namespace Test.Shared.Tui
{
    using System;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Subjects;

    /// <summary>
    /// A subject that holds every request until Release is called, so tests can see runs while they are running.
    /// Honors cancellation while waiting.
    /// </summary>
    public class GateSubject : ISubject
    {
        private readonly TaskCompletionSource<bool> _Gate;
        private int _Calls = 0;
        private int _Free = 0;

        /// <inheritdoc />
        public SubjectInfo Info { get; } = new SubjectInfo();

        /// <inheritdoc />
        public SubjectCapabilities Capabilities { get; } = new SubjectCapabilities { MultiTurn = true, SimulatedTools = false, TokenUsage = true };

        /// <summary>
        /// Requests received so far.
        /// </summary>
        public int Calls
        {
            get { return Volatile.Read(ref _Calls); }
        }

        /// <summary>
        /// Create a subject that waits on a shared gate.
        /// </summary>
        /// <param name="model">Model name reported.</param>
        /// <param name="gate">Gate; completing it lets every request through. Not null.</param>
        public GateSubject(string model, TaskCompletionSource<bool> gate)
        {
            ArgumentNullException.ThrowIfNull(gate);
            _Gate = gate;
            Info.Access = AccessKindEnum.Custom;
            Info.Model = model;
            Info.ServedModel = model;
        }

        /// <summary>
        /// Requests answered before the gate matters. Default 0, minimum 0.
        /// </summary>
        public int Free
        {
            get { return _Free; }
            set { _Free = Math.Max(0, value); }
        }

        /// <inheritdoc />
        public async Task<SubjectResponse> SendAsync(SubjectRequest request, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(request);
            if (Interlocked.Increment(ref _Calls) > Free) await _Gate.Task.WaitAsync(token).ConfigureAwait(false);
            return new SubjectResponse { Content = "ready", ServedModel = Info.Model, Usage = new TokenUsage { InputTokens = 10, OutputTokens = 2 } };
        }

        /// <inheritdoc />
        public void Dispose()
        {
        }
    }
}
