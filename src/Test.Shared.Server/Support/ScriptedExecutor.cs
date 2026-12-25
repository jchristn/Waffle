namespace Test.Shared.Server.Support
{
    using System;
    using System.Collections.Concurrent;
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Server.Core.Database;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Errors;
    using Waffle.Server.Core.Models;
    using Waffle.Server.Core.Responses;
    using Waffle.Server.Core.Runs;

    /// <summary>
    /// Plays an executor. The name of a run says what happens: <c>wait</c> works until it is paused, cancelled or released,
    /// <c>crash</c> throws, <c>refused</c> fails with a known error, and every other run ends with a report.
    /// </summary>
    public sealed class ScriptedExecutor : IRunExecutor
    {
        private int _Active = 0;
        private int _MostActive = 0;

        /// <summary>Executions by run, oldest first.</summary>
        public ConcurrentDictionary<string, ConcurrentQueue<RunExecution>> Seen { get; } = new ConcurrentDictionary<string, ConcurrentQueue<RunExecution>>();

        /// <summary>Ends every waiting run.</summary>
        public TaskCompletionSource Release { get; set; } = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        /// <summary>Most runs that were active at one time.</summary>
        public int MostActive
        {
            get { return Volatile.Read(ref _MostActive); }
        }

        /// <inheritdoc />
        public string Kind
        {
            get { return "server"; }
        }

        /// <inheritdoc />
        public Task<IReadOnlyList<RunExecutorOption>> OptionsAsync(RunWork work, CancellationToken token)
        {
            return Task.FromResult<IReadOnlyList<RunExecutorOption>>(new List<RunExecutorOption> { new RunExecutorOption { Executor = "server", Name = "Scripted", Eligible = true } });
        }

        /// <inheritdoc />
        public async Task<RunOutcome> ExecuteAsync(RunExecution execution, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(execution);
            Seen.GetOrAdd(execution.Run.Id, _ => new ConcurrentQueue<RunExecution>()).Enqueue(execution);
            int active = Interlocked.Increment(ref _Active);
            InterlockedMax(ref _MostActive, active);
            try
            {
                string name = execution.Run.Name;
                await execution.RecordAsync(new RunEvent { Severity = "info", Kind = "started", Message = "attempt " + execution.Run.Epoch }, token).ConfigureAwait(false);
                await execution.JournalAsync(new List<RunJournalEntry> { new RunJournalEntry { Kind = "trial", EntryKey = "1", Document = "{}" } }, token).ConfigureAwait(false);
                execution.Progress(new RunProgress { TotalTrials = 2, CompletedTrials = 1 });
                if (name.StartsWith("crash", StringComparison.Ordinal)) throw new InvalidOperationException("secret detail of a crash");
                if (name.StartsWith("refused", StringComparison.Ordinal)) throw new ServerException(ErrorCodes.EndpointFailed, "The model did not answer.");
                if (name.StartsWith("wait", StringComparison.Ordinal))
                {
                    TaskCompletionSource paused = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                    using CancellationTokenRegistration pause = execution.PauseRequested.Register(() => paused.TrySetResult());
                    Task first = await Task.WhenAny(Release.Task, paused.Task).WaitAsync(token).ConfigureAwait(false);
                    if (first == paused.Task) return new RunOutcome(RunStateEnum.Paused, null);
                }
                return new RunOutcome(RunStateEnum.Completed, TestReports.Parse(await TestReports.GoodAsync().ConfigureAwait(false)));
            }
            finally
            {
                Interlocked.Decrement(ref _Active);
            }
        }

        private static void InterlockedMax(ref int target, int value)
        {
            int current = Volatile.Read(ref target);
            while (value > current)
            {
                int before = Interlocked.CompareExchange(ref target, value, current);
                if (before == current) return;
                current = before;
            }
        }
    }
}
