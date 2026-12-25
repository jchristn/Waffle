namespace Test.Shared.Server.Support
{
    using System;
    using System.Collections.Concurrent;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Telemetry;
    using Waffle.Cases;
    using Waffle.Execution;
    using Waffle.Graders;
    using Waffle.Reporting;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Responses;
    using Waffle.Server.Core.Runs;
    using Waffle.Telemetry;

    /// <summary>
    /// An executor that records the scripted telemetry of two cases with two trials through the server's sink and then gives a
    /// report about the same trials. The run's name chooses what goes wrong.
    /// </summary>
    public sealed class TracingExecutor : IRunExecutor
    {
        /// <summary>
        /// Text of every content field.
        /// </summary>
        public const string Note = "a remarkable note";

        /// <summary>
        /// Executions with their sinks, by run id, in order.
        /// </summary>
        public ConcurrentDictionary<string, ConcurrentQueue<ServerTelemetrySink>> Sinks { get; } = new ConcurrentDictionary<string, ConcurrentQueue<ServerTelemetrySink>>();

        /// <summary>
        /// Holds runs named "live" between the telemetry and the report.
        /// </summary>
        public TaskCompletionSource Release { get; } = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        /// <inheritdoc />
        public string Kind
        {
            get { return "server"; }
        }

        /// <inheritdoc />
        public Task<IReadOnlyList<RunExecutorOption>> OptionsAsync(RunWork work, CancellationToken token)
        {
            return Task.FromResult<IReadOnlyList<RunExecutorOption>>(new List<RunExecutorOption> { new RunExecutorOption { Executor = "server", Name = "Tracing", Eligible = true } });
        }

        /// <inheritdoc />
        public async Task<RunOutcome> ExecuteAsync(RunExecution execution, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(execution);
            string name = execution.Run.Name;
            ServerTelemetrySink sink = new ServerTelemetrySink(execution);
            Sinks.GetOrAdd(execution.Run.Id, _ => new ConcurrentQueue<ServerTelemetrySink>()).Enqueue(sink);
            TelemetryOptions options = new TelemetryOptions
            {
                Level = name == "summary" ? TelemetryLevelEnum.Summary : TelemetryLevelEnum.Full, CaptureContent = true, Transcripts = TranscriptRetentionEnum.All, BatchSize = name == "repeat" ? 7 : 100, SinkRetries = 5, SinkRetryDelayMs = 1, Part = Math.Max(0, execution.Run.Epoch - 1)
            };
            TelemetryStatus status = await TelemetryScript.RunAsync(options, name == "repeat" ? new Repeating(sink) : sink, note: Note).ConfigureAwait(false);
            if (status.DroppedRecords > 0 || status.DroppedContent > 0) throw new InvalidOperationException("Telemetry was lost.");
            if (name == "dropped") await sink.WriteAsync(new List<TelemetryRecord> { new RunTelemetry { Id = "run_test", Status = TelemetryStatusEnum.Ok, TelemetryComplete = false, DroppedRecords = 7 } }, token).ConfigureAwait(false);
            if (name == "live") await Release.Task.WaitAsync(token).ConfigureAwait(false);
            if (name == "again" && execution.Run.Epoch == 1) return new RunOutcome(RunStateEnum.Paused, null);
            return new RunOutcome(RunStateEnum.Completed, await ReportAsync(execution.Run.CaptureContent).ConfigureAwait(false));
        }

        /// <summary>
        /// The report that fits the script.
        /// </summary>
        /// <param name="transcripts">Whether it has conversations.</param>
        /// <returns>Report.</returns>
        public static async Task<EvaluationReport> ReportAsync(bool transcripts)
        {
            EvaluationReport ret = TestReports.Parse(await TestReports.GoodAsync().ConfigureAwait(false));
            ret.Cases.Clear();
            ret.Transcripts.Clear();
            for (int c = 0; c < 2; c++)
            {
                CaseInstance instance = TelemetryScript.Case(c);
                CaseResult item = new CaseResult { CaseId = instance.CaseId, Template = instance.TemplateId, Dimension = instance.Dimension, SubDimension = instance.SubDimension, Variant = c, Score = 0.75 };
                for (int t = 1; t <= 2; t++)
                {
                    TrialResult trial = new TrialResult { Trial = t, Status = TrialStatusEnum.Graded, Score = t % 2, DurationMs = 5 };
                    trial.Checks.Add(new CheckResult { Id = "yes", Status = t == 1 ? CheckStatusEnum.Passed : CheckStatusEnum.Failed });
                    trial.Checks.Add(new CheckResult { Id = "polite", Status = CheckStatusEnum.Passed, Judged = true });
                    if (transcripts)
                    {
                        trial.TranscriptRef = c + "-" + t;
                        SessionTranscript session = new SessionTranscript { FilesBefore = new Dictionary<string, string> { { "a.txt", "one\n" } }, FilesAfter = new Dictionary<string, string> { { "a.txt", Note + "\n" } } };
                        session.Messages.Add(new ChatMessage { Role = MessageRoleEnum.User, Content = "Say yes." });
                        session.Messages.Add(new ChatMessage { Role = MessageRoleEnum.Assistant, Content = Note });
                        session.TurnResponses.Add(Note);
                        TranscriptRecord record = new TranscriptRecord { CaseId = instance.CaseId, Trial = t };
                        record.Transcript.Sessions.Add(session);
                        ret.Transcripts[trial.TranscriptRef] = record;
                    }
                    item.Trials.Add(trial);
                }
                ret.Cases.Add(item);
            }
            return ret;
        }

        // Fails once before and once after every batch, so that each is stored twice.
        private sealed class Repeating : ITelemetrySink
        {
            private readonly ITelemetrySink _Inner;
            private int _Calls = 0;

            internal Repeating(ITelemetrySink inner)
            {
                _Inner = inner;
            }

            public async Task WriteAsync(IReadOnlyList<TelemetryRecord> records, CancellationToken token)
            {
                int step = _Calls++ % 3;
                if (step == 0) throw new IOException("before");
                await _Inner.WriteAsync(records, token).ConfigureAwait(false);
                if (step == 1) throw new IOException("after");
            }

            public Task CompleteAsync(CancellationToken token)
            {
                return _Inner.CompleteAsync(token);
            }
        }
    }
}
