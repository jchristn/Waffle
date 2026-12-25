namespace Waffle.Server.Core.Runs
{
    using System;
    using System.Threading;
    using System.Threading.Channels;
    using System.Threading.Tasks;
    using SyslogLogging;
    using Waffle.Server.Core.Models;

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
        /// <param name="message">Message. At most 2,000 characters are kept.</param>
        public void Add(string kind, string severity, string? message)
        {
            Require.NotBlank(kind, nameof(kind));
            Require.NotBlank(severity, nameof(severity));
            int count = Interlocked.Increment(ref _Count);
            if (count > MaxEvents) return;
            string text = count == MaxEvents ? "Further events of this attempt are left out." : message ?? "";
            _Channel.Writer.TryWrite(new RunEvent { Kind = kind, Severity = severity, Message = text.Length > 2000 ? text.Substring(0, 2000) : text });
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
