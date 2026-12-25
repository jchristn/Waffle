namespace Waffle.Telemetry
{
    using System;
    using System.Diagnostics;

    /// <summary>
    /// Turns records into spans: phases, trials, requests, tool calls, commands and judge votes. Spans carry ids, model names
    /// and counts, never content. Thread safe (stateless).
    /// </summary>
    internal static class TelemetrySpans
    {
        internal static Activity? Start(TelemetryRecord record, TelemetryScope parent)
        {
            string? name = null;
            ActivityKind kind = ActivityKind.Internal;
            switch (record)
            {
                case PhaseTelemetry p: name = "waffle.phase " + TelemetryLabels.Name(p.Phase); break;
                case TrialTelemetry: name = "waffle.trial"; break;
                case RequestTelemetry: name = "waffle.request"; kind = ActivityKind.Client; break;
                case ToolCallTelemetry: name = "waffle.tool"; break;
                case WorkspaceCommandTelemetry: name = "waffle.command"; break;
                case JudgeVoteTelemetry: name = "waffle.judge"; break;
            }
            if (name == null) return null;
            Activity? above = null;
            for (TelemetryScope? s = parent; s != null && above == null; s = s.Parent) above = s.Activity;
            DateTimeOffset start = new DateTimeOffset(DateTime.SpecifyKind(record.StartUtc, DateTimeKind.Utc));
            Activity? ret = WaffleDiagnostics.Source.StartActivity(name, kind, above?.Context ?? default, null, null, start);
            if (ret == null) return null;
            ret.SetTag("waffle.run.id", record.RunId);
            ret.SetTag("waffle.record.id", record.Id);
            if (record.CaseId != null) ret.SetTag("waffle.case.id", record.CaseId);
            if (record.Trial != null) ret.SetTag("waffle.trial.number", record.Trial);
            return ret;
        }

        internal static void Stop(TelemetryScope scope)
        {
            Activity? a = scope.Activity;
            if (a == null) return;
            TelemetryRecord record = scope.Record;
            a.SetTag("waffle.status", TelemetryLabels.Name<TelemetryStatusEnum>(record.Status));
            switch (record)
            {
                case RequestTelemetry r:
                    a.SetTag("waffle.purpose", TelemetryLabels.Name(r.Purpose));
                    a.SetTag("gen_ai.provider.name", r.Provider);
                    a.SetTag("gen_ai.request.model", r.RequestedModel);
                    a.SetTag("gen_ai.response.model", r.ServedModel);
                    a.SetTag("gen_ai.usage.input_tokens", r.InputTokens);
                    a.SetTag("gen_ai.usage.output_tokens", r.OutputTokens);
                    a.SetTag("waffle.attempts", r.Attempts);
                    break;
                case TrialTelemetry t:
                    a.SetTag("waffle.score", t.Score);
                    a.SetTag("waffle.dimension", (scope.Parent?.Record as CaseTelemetry)?.Dimension);
                    break;
                case ToolCallTelemetry c:
                    a.SetTag("gen_ai.tool.name", c.Name);
                    break;
                case WorkspaceCommandTelemetry w:
                    a.SetTag("process.exit.code", w.ExitCode);
                    break;
                case JudgeVoteTelemetry v:
                    a.SetTag("gen_ai.request.model", v.JudgeModel);
                    a.SetTag("waffle.passed", v.Passed);
                    break;
            }
            // A failed trial or check is a result, not a fault, so only work that could not be done marks the span.
            if (record.Status == TelemetryStatusEnum.Error || record.Status == TelemetryStatusEnum.TimedOut)
                a.SetStatus(ActivityStatusCode.Error, TelemetryLabels.Name<TelemetryStatusEnum>(record.Status));
            if (record.DurationMs != null) a.SetEndTime(DateTime.SpecifyKind(record.StartUtc, DateTimeKind.Utc).AddMilliseconds(record.DurationMs.Value));
            a.Dispose();
        }
    }
}
