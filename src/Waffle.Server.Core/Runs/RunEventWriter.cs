namespace Waffle.Server.Core.Runs
{
    using System;
    using System.Linq;
    using System.Threading;
    using System.Threading.Channels;
    using System.Threading.Tasks;
    using SyslogLogging;
    using Waffle.Server.Core.Models;
    using Waffle.Server.Core.Results;

    /// <summary>
    /// Stores events of a run in order, without making the evaluator wait for the database.
    /// </summary>
    public sealed class RunEventWriter
    {
        /// <summary>
        /// Most events one attempt stores. An endpoint that fails all the time would otherwise fill the database.
        /// </summary>
        public const int MaxEvents = 5000;

        private readonly RunExecution _Execution;
        private readonly LoggingModule _Logging;
        private readonly Channel<RunEvent> _Channel = Channel.CreateUnbounded<RunEvent>(new UnboundedChannelOptions { SingleReader = true });
        private readonly Task _Loop;
        private int _Count = 0;

        /// <summary>
        /// Instantiate and start.
        /// </summary>
        /// <param name="execution">Execution.</param>
        /// <param name="logging">Log.</param>
        public RunEventWriter(RunExecution execution, LoggingModule logging)
        {
            _Execution = Require.NotNull(execution, nameof(execution));
            _Logging = Require.NotNull(logging, nameof(logging));
            _Loop = Task.Run(RunAsync);
        }

        /// <summary>
        /// Add an event.
        /// </summary>
        /// <param name="kind">Kind.</param>
        /// <param name="severity">`info`, `warning` or `error`.</param>
        /// <param name="message">Code, English text and values. At most 2,000 characters of a text are kept.</param>
        /// <param name="caseKey">Case it is about, or null.</param>
        /// <param name="trial">Trial of the case it is about, or null. Minimum 0.</param>
        public void Add(string kind, string severity, RunMessage message, string? caseKey = null, int? trial = null)
        {
            Require.NotBlank(kind, nameof(kind));
            Require.NotBlank(severity, nameof(severity));
            Require.NotNull(message, nameof(message));
            if (trial != null) Require.Range(trial.Value, 0, Int32.MaxValue, nameof(trial));
            int count = Interlocked.Increment(ref _Count);
            if (count > MaxEvents) return;
            if (count == MaxEvents)
            {
                kind = "limit";
                severity = "warning";
                message = new RunMessage(RunMessageCodes.EventsLeftOut, "Further events of this attempt are left out.");
                caseKey = null;
            }
            Run run = _Execution.Run;
            bool known = !String.IsNullOrWhiteSpace(caseKey);
            _Channel.Writer.TryWrite(new RunEvent
            {
                Kind = kind, Severity = severity, Code = message.Code, Message = Cut(message.Text), Parameters = message.Parameters.ToDictionary(p => p.Key, p => Cut(p.Value)),
                CaseId = known ? ResultIds.Case(run.Id, caseKey!) : null, TrialId = known && trial != null ? ResultIds.Trial(run.Id, caseKey!, trial.Value) : null,
                OffsetMs = run.StartedUtc == null ? null : (Require.Now() - run.StartedUtc.Value).TotalMilliseconds
            });
        }

        private static string Cut(string text)
        {
            return text.Length > 2000 ? text.Substring(0, 2000) : text;
        }

        /// <summary>
        /// Store what is left and stop.
        /// </summary>
        /// <returns>Task.</returns>
        public Task CompleteAsync()
        {
            _Channel.Writer.TryComplete();
            return _Loop;
        }

        private async Task RunAsync()
        {
            await foreach (RunEvent item in _Channel.Reader.ReadAllAsync().ConfigureAwait(false))
            {
                try
                {
                    await _Execution.RecordAsync(item).ConfigureAwait(false);
                }
                catch (Exception e)
                {
                    // Events help to understand a run. Losing one must not end it.
                    _Logging.Warn("[Runs] an event of " + _Execution.Run.Id + " could not be stored: " + e.Message);
                }
            }
        }
    }
}
