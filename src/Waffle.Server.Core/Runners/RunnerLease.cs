namespace Waffle.Server.Core.Runners
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Runner.Protocol;
    using Waffle.Server.Core.Runs;

    /// <summary>
    /// A run that was handed to a runner. What must survive a restart of the server is in the database; the rest is found out
    /// again when the runner connects.
    /// </summary>
    public sealed class RunnerLease
    {
        private readonly object _Lock = new object();
        private TaskCompletionSource _Changed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        private long _LastSequence = 0;
        private bool _IsAnswered = false;
        private bool _NeedsOffer = true;
        private bool _MayHaveOffer = true;
        private bool _IsLost = false;
        private long _FirstSequence = 0;
        private bool _HasRun = false;
        private bool _Repeats = false;
        private RunnerRunStateEnum? _State = null;
        private RunnerRunCompleted? _Completed = null;
        private RunnerRunRefused? _Refused = null;
        private RunExecution? _Execution = null;
        private readonly List<KeyValuePair<long, TimeSpan>> _Clocks = new List<KeyValuePair<long, TimeSpan>>();

        /// <summary>
        /// Run.
        /// </summary>
        public string RunId { get; }

        /// <summary>
        /// Tenant.
        /// </summary>
        public string TenantId { get; }

        /// <summary>
        /// Runner that holds it.
        /// </summary>
        public string RunnerId { get; }

        /// <summary>
        /// Number of the lease. Later leases of the run have higher numbers.
        /// </summary>
        public int Epoch { get; }

        /// <summary>
        /// When the run was handed over, in UTC.
        /// </summary>
        public DateTime OpenedUtc { get; }

        /// <summary>
        /// One message is stored at a time.
        /// </summary>
        internal SemaphoreSlim Storing { get; } = new SemaphoreSlim(1, 1);

        /// <summary>
        /// Highest message that is stored, with none missing before it. Default 0.
        /// </summary>
        public long LastSequence
        {
            get { lock (_Lock) return _LastSequence; }
        }

        /// <summary>
        /// Whether the runner has to get the offer, for the first time or again. Default true.
        /// </summary>
        public bool NeedsOffer
        {
            get { lock (_Lock) return _NeedsOffer; }
        }

        /// <summary>
        /// Whether an offer can have reached the runner. False only while it is certain that none was sent. Default true, because
        /// nothing is known about a lease from before a restart of the server.
        /// </summary>
        public bool MayHaveOffer
        {
            get { lock (_Lock) return _MayHaveOffer; }
        }

        /// <summary>
        /// Records of earlier messages belong to attempts that were given up. Default 0.
        /// </summary>
        public long FirstSequence
        {
            get { lock (_Lock) return _FirstSequence; }
        }

        /// <summary>
        /// Whether the run had started before under this lease when it last started from the beginning. Default false.
        /// </summary>
        internal bool Repeats
        {
            get { lock (_Lock) return _Repeats; }
        }

        /// <summary>
        /// Whether the runner delivered something and does not hold the run any more, so that the run has to start over. Default false.
        /// </summary>
        public bool IsLost
        {
            get { lock (_Lock) return _IsLost; }
        }

        /// <summary>
        /// Last state the runner reported, or null.
        /// </summary>
        public RunnerRunStateEnum? State
        {
            get { lock (_Lock) return _State; }
        }

        /// <summary>
        /// The end, or null while there is none.
        /// </summary>
        public RunnerRunCompleted? Completed
        {
            get { lock (_Lock) return _Completed; }
        }

        /// <summary>
        /// The refusal, or null.
        /// </summary>
        public RunnerRunRefused? Refused
        {
            get { lock (_Lock) return _Refused; }
        }

        /// <summary>
        /// Execution that waits for the results, or null.
        /// </summary>
        public RunExecution? Execution
        {
            get { lock (_Lock) return _Execution; }
        }

        /// <summary>
        /// Create.
        /// </summary>
        /// <param name="runId">Run.</param>
        /// <param name="tenantId">Tenant.</param>
        /// <param name="runnerId">Runner.</param>
        /// <param name="epoch">Number of the lease, at least 1.</param>
        /// <param name="openedUtc">When the run was handed over.</param>
        public RunnerLease(string runId, string tenantId, string runnerId, int epoch, DateTime openedUtc)
        {
            RunId = Require.NotBlank(runId, nameof(runId));
            TenantId = Require.NotBlank(tenantId, nameof(tenantId));
            RunnerId = Require.NotBlank(runnerId, nameof(runnerId));
            Epoch = Require.Range(epoch, 1, Int32.MaxValue, nameof(epoch));
            OpenedUtc = Require.Utc(openedUtc);
        }

        /// <summary>
        /// Note how far the server's clock is ahead of the runner's from a message on.
        /// </summary>
        /// <param name="sequence">First message it holds for, 0 or more. Later calls have the same or a higher number.</param>
        /// <param name="difference">Difference. Any value is valid.</param>
        internal void SetClock(long sequence, TimeSpan difference)
        {
            Require.Range(sequence, 0, Int64.MaxValue, nameof(sequence));
            lock (_Lock)
            {
                if (_Clocks.Count > 0 && _Clocks[_Clocks.Count - 1].Key > sequence) throw new ArgumentOutOfRangeException(nameof(sequence), "The clock of a later message is known.");
                _Clocks.Add(new KeyValuePair<long, TimeSpan>(sequence, difference));
            }
        }

        /// <summary>
        /// How far the server's clock was ahead of the runner's when a message arrived. The same message always gives the same
        /// answer, so that its records can be stored again with the same times.
        /// </summary>
        /// <param name="sequence">Message, 0 or more.</param>
        /// <returns>Difference, or null when none was measured.</returns>
        internal TimeSpan? ClockAt(long sequence)
        {
            Require.Range(sequence, 0, Int64.MaxValue, nameof(sequence));
            lock (_Lock)
            {
                int low = 0;
                int high = _Clocks.Count;
                while (low < high)
                {
                    int middle = low + (high - low) / 2;
                    if (_Clocks[middle].Key <= sequence) low = middle + 1;
                    else high = middle;
                }
                return low < 1 ? null : _Clocks[low - 1].Value;
            }
        }

        /// <summary>
        /// Wait until something changes.
        /// </summary>
        /// <returns>Task that ends with the next change. Take it before looking at the state.</returns>
        internal Task ChangedAsync()
        {
            lock (_Lock) return _Changed.Task;
        }

        /// <summary>
        /// Connect the execution that waits for the results.
        /// </summary>
        /// <param name="execution">Execution, or null when it ended.</param>
        internal void Attach(RunExecution? execution)
        {
            lock (_Lock) _Execution = execution;
        }

        /// <summary>
        /// Take over a stored message.
        /// </summary>
        /// <param name="message">Message.</param>
        internal void Apply(RunnerSequencedMessage message)
        {
            Require.NotNull(message, nameof(message));
            Change(() =>
            {
                _LastSequence = Math.Max(_LastSequence, message.Sequence);
                // Whoever sends results has the run.
                _NeedsOffer = false;
                _IsAnswered = true;
                if (message is RunnerRunStateMessage state)
                {
                    _State = state.State;
                    // What came before a start from the beginning does not count.
                    if (state.State == RunnerRunStateEnum.Running && !state.Continues)
                    {
                        _FirstSequence = state.Sequence;
                        _Repeats = _HasRun;
                    }
                    if (state.State == RunnerRunStateEnum.Running) _HasRun = true;
                    _NeedsOffer = state.State == RunnerRunStateEnum.WaitingForSecret;
                }
                if (message is RunnerRunCompleted completed) _Completed = completed;
            });
        }

        /// <summary>
        /// Note what a connecting runner says about the run.
        /// </summary>
        /// <param name="run">The runner's entry, or null when it does not hold the run.</param>
        internal void Held(RunnerActiveRun? run)
        {
            Change(() =>
            {
                // Its numbers would start at 1 again, so a lease with stored messages cannot be offered a second time.
                _IsLost = _Completed == null && run == null && _LastSequence > 0;
                _NeedsOffer = !_IsLost && _Completed == null && (run == null || (run.State == RunnerRunStateEnum.WaitingForSecret && !run.Finished));
                _State = run?.State ?? _State;
                if (run != null) _IsAnswered = true;
            });
        }

        /// <summary>
        /// Note that the lease was opened just now, so nobody was told about it.
        /// </summary>
        internal void Opened()
        {
            Change(() => _MayHaveOffer = false);
        }

        /// <summary>
        /// Note that the offer is being sent, so that it is not sent again until the runner loses it.
        /// </summary>
        internal void Offered()
        {
            Change(() =>
            {
                _NeedsOffer = false;
                _MayHaveOffer = true;
                _IsAnswered = false;
            });
        }

        /// <summary>
        /// Note that the runner has the run.
        /// </summary>
        internal void Accepted()
        {
            Change(() =>
            {
                _NeedsOffer = false;
                _IsAnswered = true;
            });
        }

        /// <summary>
        /// Take an offer back that did not reach the runner, so that it is sent again. An offer that was answered stays.
        /// </summary>
        internal void TakeBack()
        {
            Change(() => _NeedsOffer = _NeedsOffer || !_IsAnswered);
        }

        /// <summary>
        /// Note a refusal.
        /// </summary>
        /// <param name="message">Refusal.</param>
        internal void Refuse(RunnerRunRefused message)
        {
            Require.NotNull(message, nameof(message));
            Change(() =>
            {
                _Refused = message;
                _IsAnswered = true;
            });
        }

        /// <summary>
        /// Forget a refusal that was only for the moment, so that the run is offered again.
        /// </summary>
        internal void AskAgain()
        {
            Change(() =>
            {
                _Refused = null;
                _NeedsOffer = true;
            });
        }

        /// <summary>
        /// Wake whoever waits, because the link came or went.
        /// </summary>
        internal void Touch()
        {
            Change(() => { });
        }

        private void Change(Action action)
        {
            TaskCompletionSource changed;
            lock (_Lock)
            {
                action();
                changed = _Changed;
                _Changed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            }
            changed.TrySetResult();
        }
    }
}
