namespace Waffle.Packs
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.Json;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Execution;
    using Waffle.Graders;
    using Waffle.Reporting;
    using Waffle.Subjects;
    using Waffle.Telemetry;
    using Waffle.Workspaces;

    /// <summary>
    /// Describes the work of a pack run in the terms of the telemetry catalog: a task is a case, each attempt a session.
    /// </summary>
    internal static class PackRecorder
    {
        internal static CaseTelemetry Case(PackRunUnit unit)
        {
            ArgumentNullException.ThrowIfNull(unit);
            long prompt = RequestMapper.Bytes(unit.Task.Prompt) + RequestMapper.Bytes(unit.Task.System);
            CaseTelemetry r = new CaseTelemetry
            {
                CaseId = "pack:" + unit.Pack.Id + "/" + unit.Task.Id,
                Template = unit.Task.Id,
                Dimension = "pack:" + unit.Pack.Id,
                SubDimension = unit.Task.Grader.Type.ToString(),
                Parameters = new Dictionary<string, string>(unit.Task.Labels, StringComparer.Ordinal),
                Applicable = true,
                Sessions = 1,
                Turns = 1,
                Checks = 1,
                Graders = new List<string> { unit.Task.Grader.Type.ToString() },
                TrialsPlanned = unit.Results.Length,
                PromptBytes = prompt,
                PromptTokens = RequestGateway.EstimateTokens(unit.Task.Prompt) + RequestGateway.EstimateTokens(unit.Task.System)
            };
            r.SetMissing(TelemetryMissingEnum.NotApplicable, "caseKind", "variant", "paraphrase", "requirements", "applicabilityReason", "generatorMs", "promptHash", "referenceHash");
            return r;
        }

        internal static SessionTelemetry Session(PreparedTask prepared, IWorkspace workspace, int index)
        {
            ArgumentNullException.ThrowIfNull(prepared);
            ArgumentNullException.ThrowIfNull(workspace);
            SessionTelemetry r = new SessionTelemetry
            {
                Index = index,
                Turns = 1,
                ToolsOffered = new List<string>(),
                Resumed = false,
                SystemPrompt = prepared.System,
                SystemPromptBytes = RequestMapper.Bytes(prepared.System),
                WorkspaceId = workspace.Id,
                WorkspaceHost = workspace.HostLabel,
                WorkspacePath = workspace.LocalPath
            };
            r.SetMissing(TelemetryMissingEnum.NotApplicable, "systemPrompt", "workspacePath");
            return r;
        }

        internal static CheckTelemetry Check(PackTask task)
        {
            ArgumentNullException.ThrowIfNull(task);
            CheckTelemetry r = new CheckTelemetry
            {
                CheckId = task.Id,
                Grader = task.Grader.Type.ToString(),
                Required = true,
                ChecksInCall = 1,
                Definition = JsonSerializer.Serialize(task.Grader, PackJsonContext.Default.PackGrader),
                Expected = task.Grader.Rubric
            };
            r.SetMissing(TelemetryMissingEnum.NotApplicable, "group", "expected", "statedConfidence", "answered", "matchedPositions");
            return r;
        }

        internal static void Graded(TelemetryScope<CheckTelemetry> check, TaskResult result, string? output)
        {
            ArgumentNullException.ThrowIfNull(check);
            ArgumentNullException.ThrowIfNull(result);
            CheckTelemetry r = check.Record;
            r.Outcome = result.Outcome == TaskOutcomeEnum.Passed ? CheckStatusEnum.Passed : result.Outcome == TaskOutcomeEnum.Failed ? CheckStatusEnum.Failed : CheckStatusEnum.NotGraded;
            r.Judged = result.Grader == PackGraderTypeEnum.Rubric;
            r.Evidence = result.JudgeEvidence ?? (result.Reason.Length > 0 ? result.Reason : result.Summary);
            r.Observed = output ?? "";
            check.End(r.Outcome == CheckStatusEnum.Passed ? TelemetryStatusEnum.Ok : r.Outcome == CheckStatusEnum.Failed ? TelemetryStatusEnum.Failed : TelemetryStatusEnum.NotGraded);
        }

        /// <summary>
        /// End the record of a trial.
        /// </summary>
        internal static TelemetryStatusEnum End(TelemetryScope<TrialTelemetry> scope, TaskResult? result)
        {
            ArgumentNullException.ThrowIfNull(scope);
            TrialTelemetry r = scope.Record;
            TelemetryStatusEnum status = TelemetryStatusEnum.Canceled;
            r.Outcome = result == null ? "NotRun" : result.Outcome.ToString();
            r.Score = result?.Score;
            if (result == null) r.StopReason = TrialStopReasons.RunStopped;
            else if (result.TimedOut)
            {
                status = TelemetryStatusEnum.TimedOut;
                r.StopReason = TrialStopReasons.TrialTimeout;
                scope.Event(TelemetryEventEnum.Limit, result.Reason, "trialTimeoutSeconds");
            }
            else if (result.Outcome == TaskOutcomeEnum.CouldNotRun)
            {
                status = TelemetryStatusEnum.Error;
                r.Error = result.Reason;
            }
            else status = result.Outcome == TaskOutcomeEnum.Passed ? TelemetryStatusEnum.Ok : result.Outcome == TaskOutcomeEnum.Failed ? TelemetryStatusEnum.Failed : TelemetryStatusEnum.NotGraded;
            r.SetMissing(TelemetryMissingEnum.NotApplicable, "score", "error", "stopReason", "queueMs", "setupMs", "gradingMs", "cleanupMs");
            scope.End(status);
            return status;
        }

        internal static async Task<WorkspaceCommandResult> RunAsync(IWorkspace workspace, WorkspaceCommand command, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(workspace);
            ArgumentNullException.ThrowIfNull(command);
            WorkspaceCommandTelemetry r = new WorkspaceCommandTelemetry
            {
                Executable = command.Executable,
                Arguments = new List<string>(command.Arguments),
                WorkingDirectory = workspace.LocalPath,
                EnvironmentNames = command.Environment.Keys.OrderBy(k => k, StringComparer.Ordinal).ToList(),
                TimeoutSeconds = command.TimeoutSeconds
            };
            if (r.WorkingDirectory == null) r.SetMissing(TelemetryMissingEnum.NotAvailableOnPlatform, "workingDirectory");
            using (TelemetryScope<WorkspaceCommandTelemetry> scope = TelemetryScope.Current.Begin(r))
            {
                try
                {
                    WorkspaceCommandResult result = await workspace.RunAsync(command, token).ConfigureAwait(false);
                    Ended(r, result);
                    scope.End(!result.Started ? TelemetryStatusEnum.Error : result.TimedOut ? TelemetryStatusEnum.TimedOut : result.ExitCode == 0 ? TelemetryStatusEnum.Ok : TelemetryStatusEnum.Failed);
                    return result;
                }
                catch (Exception ex)
                {
                    r.SetMissing(TelemetryMissingEnum.NoResponse, "exitCode", "cpuMs", "peakMemoryBytes", "stdoutBytes", "stderrBytes", "stdoutTruncated", "stderrTruncated", "output", "stdout", "stderr", "timedOut");
                    scope.Fail(ex);
                    throw;
                }
            }
        }

        private static void Ended(WorkspaceCommandTelemetry r, WorkspaceCommandResult result)
        {
            r.TimedOut = result.TimedOut;
            if (result.Started && !result.TimedOut) r.ExitCode = result.ExitCode;
            else r.SetMissing(TelemetryMissingEnum.NoResponse, "exitCode");
            r.Stdout = result.StandardOutput;
            r.Stderr = result.StandardError;
            r.StdoutBytes = result.StandardOutputBytes ?? RequestMapper.Bytes(result.StandardOutput);
            r.StderrBytes = result.StandardErrorBytes ?? RequestMapper.Bytes(result.StandardError);
            r.StdoutTruncated = result.StandardOutputTruncated ?? result.OutputTruncated;
            r.StderrTruncated = result.StandardErrorTruncated ?? result.OutputTruncated;
            r.CpuMs = result.CpuMs;
            r.PeakMemoryBytes = result.PeakMemoryBytes;
            r.Output = result.Output == null ? null : new List<OutputPart>(result.Output);
            // A command that ends before the first reading leaves none, and a host's own workspace may not measure at all.
            r.SetMissing(TelemetryMissingEnum.NotRecorded, "cpuMs", "peakMemoryBytes", "output");
        }
    }
}
