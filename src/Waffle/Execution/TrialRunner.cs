namespace Waffle.Execution
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics;
    using System.Globalization;
    using System.Linq;
    using System.Text;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Cases;
    using Waffle.Exceptions;
    using Waffle.Subjects;
    using Waffle.Subjects.Harness;
    using Waffle.Subjects.ToolLoop;
    using Waffle.Telemetry;

    /// <summary>
    /// Runs one trial of one case against the subject: text sessions, simulated tool loops, harness episodes in a sandbox,
    /// or harness episodes with the simulated tools behind an MCP server. Thread safe (stateless; each call has its own state).
    /// </summary>
    public static class TrialRunner
    {
        /// <summary>
        /// Run a trial.
        /// </summary>
        /// <param name="testCase">Case. Not null.</param>
        /// <param name="gateway">Request gateway. Not null.</param>
        /// <param name="settings">Settings. Not null.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Outcome. Errors after retries are captured in Error, not thrown.</returns>
        /// <exception cref="OperationCanceledException">Canceled.</exception>
        public static Task<TrialOutcome> RunAsync(CaseInstance testCase, RequestGateway gateway, TrialRunSettings settings, CancellationToken token)
        {
            return RunAsync(testCase, gateway, settings, new TrialOutcome(), token);
        }

        internal static async Task<TrialOutcome> RunAsync(CaseInstance testCase, RequestGateway gateway, TrialRunSettings settings, TrialOutcome outcome, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(testCase);
            ArgumentNullException.ThrowIfNull(gateway);
            ArgumentNullException.ThrowIfNull(settings);
            ArgumentNullException.ThrowIfNull(outcome);

            // A case may raise the tool-iteration limit for itself (never lower it), up to 100.
            if (testCase.ToolIterations != null && testCase.ToolIterations.Value > settings.MaxToolIterations)
                settings = settings.WithMaxToolIterations(Math.Min(100, testCase.ToolIterations.Value));

            Stopwatch sw = Stopwatch.StartNew();
            try
            {
                foreach (SessionScript script in testCase.Sessions)
                {
                    SessionScript session = TakeOver(script, outcome.Transcript.Sessions.LastOrDefault());
                    SessionTranscript st = new SessionTranscript();
                    outcome.Counters.At(outcome.Transcript.Sessions.Count, 0, 0);
                    outcome.Transcript.Sessions.Add(st);
                    IEpisodeSubject? episodic = gateway.Subject as IEpisodeSubject;
                    if (episodic != null && session.Tools != null && CaseApplicability.UsesToolServer(testCase, episodic.Capabilities))
                        await ToolServerSession.RunAsync(session, st, episodic, gateway, settings, outcome.Counters, token).ConfigureAwait(false);
                    else if (episodic != null && gateway.Subject.Capabilities.SandboxTools)
                        await RunHarnessSessionAsync(session, st, episodic, gateway, settings, outcome.Counters, token).ConfigureAwait(false);
                    else
                        await RunApiSessionAsync(session, st, gateway, settings, outcome.Counters, token).ConfigureAwait(false);
                }
            }
            catch (PromptCutException ex)
            {
                outcome.PromptCut = ex.Message;
            }
            catch (ToolsUnsupportedException ex)
            {
                outcome.Error = ex.Message;
                outcome.ToolsUnsupported = true;
            }
            catch (SubjectException ex)
            {
                outcome.Error = ex.Message;
            }
            catch (SandboxException ex)
            {
                outcome.Error = "sandbox error: " + ex.Message;
            }
            finally
            {
                sw.Stop();
                outcome.DurationMs = sw.ElapsedMilliseconds;
            }
            return outcome;
        }

        // The session with the files that it takes over from the one before. The case itself is shared by all trials and stays as it is.
        private static SessionScript TakeOver(SessionScript session, SessionTranscript? before)
        {
            if (session.CarriedFiles == null || session.CarriedFiles.Count < 1 || session.Tools == null) return session;
            ToolEnvironment env = session.Tools;
            Dictionary<string, string> files = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (KeyValuePair<string, string> f in env.Files) files[VirtualFileSystem.NormalizePath(f.Key)] = f.Value;
            foreach (string path in session.CarriedFiles)
            {
                string at = VirtualFileSystem.NormalizePath(path);
                string? left;
                if (before?.FilesAfter != null && before.FilesAfter.TryGetValue(at, out left)) files[at] = left;
                else files.Remove(at);
            }
            return new SessionScript
            {
                System = session.System,
                Turns = session.Turns,
                Tools = new ToolEnvironment { Tools = env.Tools, CustomTools = env.CustomTools, Files = files, Scripted = env.Scripted, Actions = env.Actions, FailWrites = env.FailWrites }
            };
        }

        private static async Task RunApiSessionAsync(SessionScript session, SessionTranscript st, RequestGateway gateway, TrialRunSettings settings, TrialCounters counters, CancellationToken token)
        {
            SimulatedToolHost? host = null;
            using (TelemetryScope.Current.Stage(TelemetryStageEnum.Setup))
            {
                if (session.Tools != null && settings.ToolsEnabled)
                {
                    host = new SimulatedToolHost(session.Tools);
                    st.FilesBefore = host.Files.Snapshot();
                }
            }
            using (TelemetryScope<SessionTelemetry> recorded = TelemetryScope.Current.Begin(CaseMapper.From(session, counters.Session, host?.Definitions.Select(d => d.Name))))
            {
                try
                {
                    await RunApiTurnsAsync(session, st, host, gateway, settings, counters, token).ConfigureAwait(false);
                    if (host != null) st.FilesAfter = host.Files.Snapshot();
                    if (host != null && recorded.Keeps(TelemetryRecordKindEnum.FileChange))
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

        private static async Task RunApiTurnsAsync(SessionScript session, SessionTranscript st, SimulatedToolHost? host, RequestGateway gateway, TrialRunSettings settings, TrialCounters counters, CancellationToken token)
        {
            if (!String.IsNullOrEmpty(session.System)) st.Messages.Add(new ChatMessage { Role = MessageRoleEnum.System, Content = session.System });

            List<ChatMessage> history = new List<ChatMessage>();
            PromptWatch watch = new PromptWatch(gateway.Subject.Capabilities.InputIncludesCached);
            for (int turnIndex = 0; turnIndex < session.Turns.Count; turnIndex++)
            {
                TurnBranch? branch = TurnPicker.Pick(session.Turns[turnIndex], st.ToolCalls.Where(c => c.Turn == turnIndex - 1), host?.Files, st.TurnResponses.LastOrDefault());
                TurnPicker.Record(session, st, branch);
                TurnScript turn = branch?.Turn ?? session.Turns[turnIndex];
                if (turn.Given != null)
                {
                    AddGiven(turn, turnIndex, history, st);
                    continue;
                }
                using (TelemetryScope<TurnTelemetry> told = TelemetryScope.Current.Begin(CaseMapper.Turn(turn.User, turnIndex)))
                {
                    try
                    {
                        string final = await RunApiTurnAsync(session, turn, turnIndex, history, watch, st, host, told, gateway, settings, counters, token).ConfigureAwait(false);
                        st.TurnResponses.Add(final);
                        CaseMapper.Answered(told.Record, final);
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

        // A turn whose reply is fixed: the subject finds it in the conversation like a reply of its own.
        private static void AddGiven(TurnScript turn, int turnIndex, List<ChatMessage> history, SessionTranscript st)
        {
            string given = turn.Given ?? "";
            foreach (ChatMessage m in new ChatMessage[] { new ChatMessage { Role = MessageRoleEnum.User, Content = turn.User }, new ChatMessage { Role = MessageRoleEnum.Assistant, Content = given } })
            {
                history.Add(m);
                st.Messages.Add(m);
            }
            st.TurnResponses.Add(given);
            using (TelemetryScope<TurnTelemetry> told = TelemetryScope.Current.Begin(CaseMapper.Turn(turn.User, turnIndex)))
            {
                CaseMapper.Answered(told.Record, given);
                told.End();
            }
        }

        private static async Task<string> RunApiTurnAsync(SessionScript session, TurnScript turn, int turnIndex, List<ChatMessage> history, PromptWatch watch, SessionTranscript st, SimulatedToolHost? host, TelemetryScope<TurnTelemetry> told, RequestGateway gateway,
            TrialRunSettings settings, TrialCounters counters, CancellationToken token)
        {
            ChatMessage user = new ChatMessage { Role = MessageRoleEnum.User, Content = turn.User };
            history.Add(user);
            st.Messages.Add(user);

            string final = "";
            int step = 0;
            while (true)
            {
                token.ThrowIfCancellationRequested();
                SubjectRequest request = new SubjectRequest
                {
                    System = session.System,
                    Messages = new List<ChatMessage>(history),
                    Tools = host != null ? host.Definitions : new List<ToolDefinition>(),
                    Sampling = settings.Sampling,
                    Context = settings.Context
                };
                settings.Policy?.Apply(request);
                counters.At(counters.Session, turnIndex, step);
                SubjectResponse response = await gateway.SendAsync(request, counters, settings.Policy, token).ConfigureAwait(false);
                st.MalformedCalls += response.MalformedToolCalls;
                try
                {
                    watch.Check(session.System, history, turnIndex, response.Usage);
                }
                catch (PromptCutException)
                {
                    // The reply stays in the transcript, so that a reader can see what the cut led to.
                    st.Messages.Add(new ChatMessage { Role = MessageRoleEnum.Assistant, Content = response.Content ?? "", ToolCalls = response.ToolCalls.Count > 0 ? new List<ToolCall>(response.ToolCalls) : null });
                    throw;
                }

                if (host == null || response.ToolCalls.Count < 1)
                {
                    ChatMessage assistant = new ChatMessage { Role = MessageRoleEnum.Assistant, Content = response.Content ?? "", ProviderContent = response.ProviderContent };
                    if (response.ToolCalls.Count > 0) assistant.ToolCalls = new List<ToolCall>(response.ToolCalls);
                    history.Add(assistant);
                    st.Messages.Add(assistant);
                    final = response.Content ?? "";
                    break;
                }

                if (step >= settings.MaxToolIterations)
                {
                    st.IterationLimitReached = true;
                    told.Record.IterationLimitReached = true;
                    told.Event(TelemetryEventEnum.Limit, "The model asked for more tool rounds than the limit allows.", "maxToolIterations");
                    ChatMessage assistant = new ChatMessage { Role = MessageRoleEnum.Assistant, Content = response.Content ?? "", ToolCalls = new List<ToolCall>(response.ToolCalls) };
                    st.Messages.Add(assistant);
                    final = response.Content ?? "";
                    break;
                }

                List<ToolCall> calls = new List<ToolCall>();
                for (int i = 0; i < response.ToolCalls.Count; i++)
                {
                    ToolCall c = response.ToolCalls[i];
                    string id = String.IsNullOrEmpty(c.Id) ? "call_" + turnIndex.ToString(CultureInfo.InvariantCulture) + "_" + step.ToString(CultureInfo.InvariantCulture) + "_" + i.ToString(CultureInfo.InvariantCulture) : c.Id;
                    calls.Add(new ToolCall { Id = id, Name = c.Name, ArgumentsJson = String.IsNullOrWhiteSpace(c.ArgumentsJson) ? "{}" : c.ArgumentsJson });
                }
                ChatMessage withCalls = new ChatMessage { Role = MessageRoleEnum.Assistant, Content = response.Content ?? "", ToolCalls = calls, ProviderContent = response.ProviderContent };
                history.Add(withCalls);
                st.Messages.Add(withCalls);

                foreach (ToolCall call in calls)
                {
                    long began = Stopwatch.GetTimestamp();
                    ToolExecutionResult result = host.Execute(call);
                    told.Write(RequestMapper.From(call, result, step, Stopwatch.GetElapsedTime(began).TotalMilliseconds));
                    if (result.Malformed) st.MalformedCalls++;
                    st.ToolCalls.Add(new ToolCallRecord
                    {
                        Turn = turnIndex,
                        Step = step,
                        Name = call.Name,
                        ArgumentsJson = call.ArgumentsJson,
                        Result = result.Result,
                        IsError = result.IsError,
                        Malformed = result.Malformed,
                        ExitCode = result.ExitCode
                    });
                    ChatMessage toolMsg = new ChatMessage { Role = MessageRoleEnum.Tool, Content = result.Result, ToolCallId = call.Id, Name = call.Name };
                    history.Add(toolMsg);
                    st.Messages.Add(toolMsg);
                }
                step++;
            }
            return final;
        }

        private static async Task RunHarnessSessionAsync(SessionScript session, SessionTranscript st, IEpisodeSubject subject, RequestGateway gateway, TrialRunSettings settings, TrialCounters counters, CancellationToken token)
        {
            if (session.Turns.Any(t => t.Given != null)) throw new SubjectException("The conversation has a reply that the model did not write, and a harness keeps its own conversation.", null, false);
            ToolEnvironment env = session.Tools ?? new ToolEnvironment();
            Sandbox? sandbox = null;
            try
            {
                bool hasScripts = (env.Scripted != null && env.Scripted.Count > 0) || (env.CustomTools != null && env.CustomTools.Count > 0)
                    || (env.Tools ?? new List<string>()).Any(t => t != StandardTools.ReadFile && t != StandardTools.WriteFile && t != StandardTools.ListFiles && t != StandardTools.DeletePath);
                using (TelemetryScope.Current.Stage(TelemetryStageEnum.Setup))
                {
                    sandbox = Sandbox.Create(settings.SandboxRoot);
                    sandbox.Keep = settings.KeepSandboxes;
                    sandbox.WriteFiles(env.Files ?? new Dictionary<string, string>());
                    sandbox.ProtectFiles(env.FailWrites ?? new List<string>());
                    if (hasScripts) sandbox.InstallToolScripts(env);
                    st.FilesBefore = sandbox.Snapshot();
                }
                using (TelemetryScope<SessionTelemetry> recorded = TelemetryScope.Current.Begin(CaseMapper.From(session, counters.Session, env.Tools)))
                {
                    try
                    {
                        await RunHarnessTurnsAsync(session, st, env, sandbox, hasScripts, subject, gateway, settings, counters, token).ConfigureAwait(false);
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
                using (TelemetryScope.Current.Stage(TelemetryStageEnum.Cleanup)) sandbox?.Dispose();
            }
        }

        private static async Task RunHarnessTurnsAsync(SessionScript session, SessionTranscript st, ToolEnvironment env, Sandbox sandbox, bool hasScripts, IEpisodeSubject subject, RequestGateway gateway,
            TrialRunSettings settings, TrialCounters counters, CancellationToken token)
        {
            if (!String.IsNullOrEmpty(session.System)) st.Messages.Add(new ChatMessage { Role = MessageRoleEnum.System, Content = session.System });

            // Tool calls per turn: the scripts' command log lines written during the turn, then the file edits the
            // harness made with its own tools, rebuilt from the sandbox diff of the turn.
            Dictionary<string, string> previous = st.FilesBefore ?? new Dictionary<string, string>();
            List<ToolCallRecord> calls = new List<ToolCallRecord>();
            int scriptedSeen = 0;
            for (int turnIndex = 0; turnIndex < session.Turns.Count; turnIndex++)
            {
                TurnBranch? branch = TurnPicker.Pick(session.Turns[turnIndex], calls.Where(c => c.Turn == turnIndex - 1), new VirtualFileSystem(previous), st.TurnResponses.LastOrDefault());
                TurnPicker.Record(session, st, branch);
                string prompt = (branch?.Turn ?? session.Turns[turnIndex]).User;
                if (hasScripts && turnIndex == 0)
                    prompt += "\n\nThe tools for this task are scripts in .waffle/bin, described in .waffle/TOOLS.md. Run them from the working directory.";
                st.Messages.Add(new ChatMessage { Role = MessageRoleEnum.User, Content = prompt });
                EpisodeRequest req = new EpisodeRequest
                {
                    Prompt = prompt,
                    System = session.System,
                    SandboxDirectory = sandbox.Directory,
                    Resume = turnIndex > 0,
                    AttemptTimeoutSeconds = settings.Policy?.AttemptTimeoutSeconds,
                    Sampling = settings.Sampling,
                    Context = settings.Context
                };
                counters.At(counters.Session, turnIndex, 0);
                using (TelemetryScope<TurnTelemetry> told = TelemetryScope.Current.Begin(CaseMapper.Turn(prompt, turnIndex)))
                {
                    try
                    {
                        EpisodeResult result = await gateway.RunEpisodeAsync(subject, req, counters, settings.Policy, token).ConfigureAwait(false);
                        st.Messages.Add(new ChatMessage { Role = MessageRoleEnum.Assistant, Content = result.FinalMessage ?? "" });
                        st.TurnResponses.Add(result.FinalMessage ?? "");
                        List<ToolCallRecord> scripted = ReconstructToolCalls(sandbox.ReadCommandLog(), env);
                        Dictionary<string, string> now = sandbox.Snapshot();
                        List<ToolCallRecord> turnCalls = scripted.Skip(scriptedSeen).ToList();
                        foreach (ToolCallRecord c in turnCalls) c.Turn = turnIndex;
                        scriptedSeen = Math.Max(scriptedSeen, scripted.Count);
                        turnCalls.AddRange(SandboxToolCalls.FromDiff(previous, now, env, turnIndex));
                        foreach (ToolCallRecord c in turnCalls)
                        {
                            c.Step = calls.Count;
                            calls.Add(c);
                            told.Write(RequestMapper.From(c));
                        }
                        if (told.Keeps(TelemetryRecordKindEnum.FileChange))
                            foreach (FileChangeTelemetry f in FileChangeMapper.FromText(previous, now)) told.Write(f);
                        previous = now;
                        CaseMapper.Answered(told.Record, result.FinalMessage ?? "");
                        told.End();
                    }
                    catch (Exception ex)
                    {
                        told.Fail(ex);
                        throw;
                    }
                }
            }

            st.FilesAfter = previous;
            st.CommandLog = sandbox.ReadCommandLog();
            if (session.Turns.Count > 0)
            {
                // Lines written by a process that outlived the last turn still count, as part of that turn.
                foreach (ToolCallRecord late in ReconstructToolCalls(st.CommandLog, env).Skip(scriptedSeen))
                {
                    late.Turn = session.Turns.Count - 1;
                    late.Step = calls.Count;
                    calls.Add(late);
                }
            }
            st.ToolCalls = calls;
        }

        /// <summary>
        /// Rebuild tool call records from a sandbox command log ("tool arguments" per line), replaying the scripted
        /// results to recover each call's result and error state.
        /// </summary>
        /// <param name="log">Command log lines.</param>
        /// <param name="environment">Tool environment.</param>
        /// <returns>Records.</returns>
        public static List<ToolCallRecord> ReconstructToolCalls(List<string> log, ToolEnvironment environment)
        {
            Guard.NoNulls(log, nameof(log));
            ArgumentNullException.ThrowIfNull(environment);
            List<ToolCallRecord> ret = new List<ToolCallRecord>();
            Dictionary<string, int> counters = new Dictionary<string, int>(StringComparer.Ordinal);
            int step = 0;
            foreach (string line in log ?? new List<string>())
            {
                if (String.IsNullOrWhiteSpace(line)) continue;
                string trimmed = line.Trim();
                int sp = trimmed.IndexOf(' ');
                string name = sp < 0 ? trimmed : trimmed.Substring(0, sp);
                string args = sp < 0 ? "" : trimmed.Substring(sp + 1);
                StringBuilder json = new StringBuilder();
                json.Append("{\"args\":").Append(System.Text.Json.JsonSerializer.Serialize(args, Serialization.WaffleJsonContext.Default.String)).Append('}');
                List<ScriptedToolResult> scripted = (environment.Scripted ?? new List<ScriptedToolResult>()).Where(s => s.Tool == name).ToList();
                ToolCallRecord rec = new ToolCallRecord { Turn = 0, Step = step++, Name = name, ArgumentsJson = json.ToString() };
                if (scripted.Count > 0)
                {
                    int n;
                    counters.TryGetValue(name, out n);
                    counters[name] = n + 1;
                    ScriptedToolResult s = scripted[Math.Min(n, scripted.Count - 1)];
                    rec.Result = s.Result;
                    rec.IsError = s.IsError;
                    rec.ExitCode = s.ExitCode;
                }
                ret.Add(rec);
            }
            return ret;
        }
    }
}
