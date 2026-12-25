namespace Test.Shared.Server.Docs
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Server.Support;
    using Waffle.Server.Core.Database;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Models;

    /// <summary>
    /// Records that the server does not make itself yet, for the examples in the documents.
    /// </summary>
    internal static class SampleTrace
    {
        /// <summary>
        /// Store them.
        /// </summary>
        /// <param name="host">Server.</param>
        /// <param name="trial">Trial they belong to.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Id of a job that can be cancelled, and of one that can run again.</returns>
        public static async Task<List<string>> StoreAsync(ServerHost host, Trial trial, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(host);
            ArgumentNullException.ThrowIfNull(trial);
            IDatabase db = host.Server.Services.Database;
            string t = trial.TenantId;
            string r = trial.RunId;
            ModelRequest request = await db.ModelRequests.CreateAsync(new ModelRequest { TenantId = t, RunId = r, TrialId = trial.Id, Purpose = "subject", Provider = "openai", RequestedModel = "small-model", ServedModel = "small-model-2026-10", EndpointHost = "127.0.0.1", StreamingMode = "auto", Streamed = true, MessageCount = 2, EstimatedInputTokens = 180, StartOffsetMs = 12.4, DurationMs = 842.7, Attempts = 1, Status = "completed", FinishReason = "stop", InputTokens = 176, OutputTokens = 64, TokensSource = "provider", CostUsd = 0.000124m }, token).ConfigureAwait(false);
            await db.RequestAttempts.CreateAsync(new RequestAttempt { TenantId = t, RunId = r, RequestId = request.Id, TrialId = trial.Id, Number = 1, StartOffsetMs = 12.4, ConnectionOpened = true, ConnectMs = 0.6, HeadersMs = 203.1, FirstByteMs = 204.9, FirstTextMs = 211.3, FirstOutputMs = 211.3, LastOutputMs = 838.2, TotalMs = 842.7, GapMedianMs = 9.7, GapP95Ms = 14.2, GapMaxMs = 31.5, OutputParts = 62, RequestBytes = 912, ResponseBytes = 15204, HttpVersion = "1.1", StatusCode = 200, RetryDecision = "none", FinishReason = "stop" }, token).ConfigureAwait(false);
            await db.ToolCalls.CreateAsync(new ToolCallRecord { TenantId = t, RunId = r, TrialId = trial.Id, TurnIndex = 0, Step = 1, Name = "get_weather", ArgumentsPreview = "{\"city\":\"Oslo\"}", ResultPreview = "4 degrees, rain", ResultBytes = 15, StartOffsetMs = 851.2, DurationMs = 0.4 }, token).ConfigureAwait(false);
            await db.WorkspaceCommands.CreateAsync(new WorkspaceCommand { TenantId = t, RunId = r, TrialId = trial.Id, Executable = "dotnet", Arguments = new List<string> { "test" }, WorkingDirectory = "src", ExitCode = 0, StartOffsetMs = 1204, DurationMs = 5310.8, StdoutBytes = 1822 }, token).ConfigureAwait(false);
            await db.FileChanges.CreateAsync(new FileChange { TenantId = t, RunId = r, TrialId = trial.Id, Path = "src/Parser.cs", Operation = "modified", SizeBefore = 2210, SizeAfter = 2384, LinesBefore = 71, LinesAfter = 76, LineEndings = "lf" }, token).ConfigureAwait(false);
            await db.JudgeVotes.CreateAsync(new JudgeVote { TenantId = t, RunId = r, TrialId = trial.Id, VoteNumber = 1, JudgeModel = "judge-model", Passed = true, Confidence = 0.9, Evidence = "The summary names all three causes.", Attempts = 1, Agreement = 1 }, token).ConfigureAwait(false);
            await db.HarnessEvents.CreateAsync(new HarnessEvent { TenantId = t, RunId = r, TrialId = trial.Id, Sequence = 1, EventType = "toolCall", OffsetMs = 640.2 }, token).ConfigureAwait(false);
            await db.RunPhases.CreateAsync(new RunPhase { TenantId = t, RunId = r, Name = "behavior", DurationMs = 1840.2 }, token).ConfigureAwait(false);
            await db.PerformanceSummaries.CreateAsync(new PerformanceSummary { TenantId = t, RunId = r, Probe = "latency", Workload = "short", Metric = "firstOutputMs", Unit = "ms", Concurrency = 1, SampleCount = 20, Minimum = 188.2, Median = 211.4, Mean = 215.9, Maximum = 290.7, StandardDeviation = 24.1, P95 = 268.3 }, token).ConfigureAwait(false);
            await db.PerformanceSamples.CreateAsync(new PerformanceSample { TenantId = t, RunId = r, Probe = "latency", Workload = "short", Concurrency = 1, TargetInputTokens = 128, InputTokens = 131, OutputTokens = 64, TokensSource = "provider", HeadersMs = 201.7, FirstByteMs = 203.8, FirstOutputMs = 211.4, LastOutputMs = 834.9, TotalMs = 839.1, OutputTokensPerSecond = 101.05, EndToEndTokensPerSecond = 76.27, Status = "completed" }, token).ConfigureAwait(false);
            await db.TaskResults.CreateAsync(new TaskResult { TenantId = t, RunId = r, PackName = "Pack", Task = "t1", TrialNumber = 1, Outcome = "passed", Score = 1, DurationMs = 61240, TrialId = trial.Id }, token).ConfigureAwait(false);
            await db.Trials.CreateAsync(new Trial { TenantId = t, RunId = r, CaseId = trial.CaseId, CaseKey = trial.CaseKey, Template = trial.Template, Dimension = trial.Dimension, SubDimension = trial.SubDimension, TrialNumber = 2, Position = 1000, Status = "error", ErrorClass = "rateLimited", Error = "The endpoint answered 429." }, token).ConfigureAwait(false);
            Runner runner = await db.Runners.CreateAsync(new Runner { TenantId = t, Name = "workstation", Labels = new List<string> { "gpu" }, State = RunnerStateEnum.Offline, Version = "0.2.0", Platform = "linux-x64", Capabilities = new List<string> { "harness:claude" }, MaxRuns = 1 }, token).ConfigureAwait(false);
            await db.RunnerEvents.CreateAsync(new RunnerEvent { TenantId = t, RunnerId = runner.Id, EventType = "connected" }, token).ConfigureAwait(false);
            Job running = await db.Jobs.CreateAsync(new Job { TenantId = t, Kind = "export", State = JobStateEnum.Running, Attempts = 1, LeaseOwner = "example", LeaseUntilUtc = DateTime.UtcNow.AddHours(1), StartedUtc = DateTime.UtcNow }, token).ConfigureAwait(false);
            Job failed = await db.Jobs.CreateAsync(new Job { TenantId = t, Kind = "export", State = JobStateEnum.Failed, Attempts = 3, ErrorCode = "internalError", ErrorMessage = "The disk was full.", StartedUtc = DateTime.UtcNow, CompletedUtc = DateTime.UtcNow }, token).ConfigureAwait(false);
            return new List<string> { running.Id, failed.Id };
        }
    }
}
