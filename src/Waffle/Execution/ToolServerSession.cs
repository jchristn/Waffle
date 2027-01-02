namespace Waffle.Execution
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Cases;
    using Waffle.Subjects;
    using Waffle.Subjects.Harness;
    using Waffle.Subjects.ToolLoop;
    using Waffle.Subjects.ToolServer;
    using Waffle.Telemetry;

    /// <summary>
    /// A session in which a harness works with the simulated tools of the case, through an MCP server that runs as long as the
    /// session. The transcript has the form that an API subject leaves. Thread safe (stateless).
    /// </summary>
    internal static class ToolServerSession
    {
        /// <summary>
        /// What the first prompt says about the tools. It names no tool and does not say whether the task needs one.
        /// </summary>
        internal const string Note = "\n\nThe tools for this conversation come from the MCP server \"" + ToolServerEndpoint.ServerName + "\". Their names may be shown with a prefix, such as mcp__" + ToolServerEndpoint.ServerName
            + "__. Use no other tools. Files that belong to the task, if there are any, can be reached only through these tools, not in the working folder.";

        internal static async Task RunAsync(SessionScript session, SessionTranscript st, IEpisodeSubject subject, RequestGateway gateway, TrialRunSettings settings, TrialCounters counters, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(session);
            ArgumentNullException.ThrowIfNull(st);
            ArgumentNullException.ThrowIfNull(subject);
            ArgumentNullException.ThrowIfNull(gateway);
            ArgumentNullException.ThrowIfNull(settings);
            ArgumentNullException.ThrowIfNull(counters);
            Sandbox? sandbox = null;
            CaseToolServer? server = null;
            try
            {
                using (TelemetryScope.Current.Stage(TelemetryStageEnum.Setup))
                {
                    sandbox = Sandbox.Create(settings.SandboxRoot);
                    sandbox.Keep = settings.KeepSandboxes;
                    server = CaseToolServer.Start(session.Tools ?? new ToolEnvironment());
                    st.FilesBefore = server.Files();
                }
                using (TelemetryScope<SessionTelemetry> recorded = TelemetryScope.Current.Begin(CaseMapper.From(session, counters.Session, server.ToolNames)))
                {
                    try
                    {
                        await TurnsAsync(session, st, sandbox, server, subject, gateway, settings, counters, token).ConfigureAwait(false);
                        st.FilesAfter = server.Files();
                        if (recorded.Keeps(TelemetryRecordKindEnum.FileChange))
                            foreach (FileChangeTelemetry f in FileChangeMapper.FromText(st.FilesBefore, st.FilesAfter)) recorded.Write(f);
                        recorded.End();
                    }
                    catch (Exception ex)
                    {
                        recorded.Fail(ex);
                        throw;
                    }
                }
            }
            finally
            {
                using (TelemetryScope.Current.Stage(TelemetryStageEnum.Cleanup))
                {
                    server?.Dispose();
                    sandbox?.Dispose();
                }
            }
        }

        private static async Task TurnsAsync(SessionScript session, SessionTranscript st, Sandbox sandbox, CaseToolServer server, IEpisodeSubject subject, RequestGateway gateway, TrialRunSettings settings, TrialCounters counters, CancellationToken token)
        {
            if (!String.IsNullOrEmpty(session.System)) st.Messages.Add(new ChatMessage { Role = MessageRoleEnum.System, Content = session.System });
            for (int turn = 0; turn < session.Turns.Count; turn++)
            {
                TurnBranch? branch = TurnPicker.Pick(session.Turns[turn], st.ToolCalls.Where(c => c.Turn == turn - 1), new VirtualFileSystem(server.Files()), st.TurnResponses.LastOrDefault());
                TurnPicker.Record(session, st, branch);
                string prompt = (branch?.Turn ?? session.Turns[turn]).User + (turn == 0 ? Note : "");
                st.Messages.Add(new ChatMessage { Role = MessageRoleEnum.User, Content = prompt });
                EpisodeRequest request = new EpisodeRequest
                {
                    Prompt = prompt,
                    System = session.System,
                    SandboxDirectory = sandbox.Directory,
                    Resume = turn > 0,
                    AttemptTimeoutSeconds = settings.Policy?.AttemptTimeoutSeconds,
                    Sampling = settings.Sampling,
                    Context = settings.Context
                };
                counters.At(counters.Session, turn, 0);
                using (TelemetryScope<TurnTelemetry> told = TelemetryScope.Current.Begin(CaseMapper.Turn(prompt, turn)))
                {
                    try
                    {
                        EpisodeResult result;
                        try
                        {
                            result = await gateway.RunEpisodeAsync(new ToolServerSubject(subject, server, turn), request, counters, settings.Policy, token).ConfigureAwait(false);
                        }
                        finally
                        {
                            // What a failed episode did before it failed stays visible too.
                            Record(st, server, turn, told);
                        }
                        st.Messages.Add(new ChatMessage { Role = MessageRoleEnum.Assistant, Content = result.FinalMessage });
                        st.TurnResponses.Add(result.FinalMessage);
                        CaseMapper.Answered(told.Record, result.FinalMessage);
                        told.End();
                    }
                    catch (Exception ex)
                    {
                        told.Fail(ex);
                        throw;
                    }
                }
            }
        }

        // A harness does not show which calls came in one reply, so each call is a step of its own.
        private static void Record(SessionTranscript st, CaseToolServer server, int turn, TelemetryScope<TurnTelemetry> told)
        {
            int step = 0;
            foreach (ServedCall served in server.Calls().Where(c => c.Turn == turn))
            {
                told.Write(RequestMapper.From(served.Call, served.Result, step, served.DurationMs));
                if (served.Result.Malformed) st.MalformedCalls++;
                st.ToolCalls.Add(new ToolCallRecord
                {
                    Turn = turn,
                    Step = step,
                    Name = served.Call.Name,
                    ArgumentsJson = served.Call.ArgumentsJson,
                    Result = served.Result.Result,
                    IsError = served.Result.IsError,
                    Malformed = served.Result.Malformed,
                    ExitCode = served.Result.ExitCode
                });
                st.Messages.Add(new ChatMessage { Role = MessageRoleEnum.Assistant, ToolCalls = new List<ToolCall> { served.Call } });
                st.Messages.Add(new ChatMessage { Role = MessageRoleEnum.Tool, Content = served.Result.Result, ToolCallId = served.Call.Id, Name = served.Call.Name });
                step++;
            }
            if (!server.LimitReached) return;
            st.IterationLimitReached = true;
            told.Record.IterationLimitReached = true;
            told.Event(TelemetryEventEnum.Limit, "The harness made more tool calls in one turn than the tool server allows.", "maxCallsPerTurn");
        }
    }
}
