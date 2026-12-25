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

    /// <summary>
    /// Runs one trial of one case against the subject: text sessions, simulated tool loops, or harness episodes in a
    /// sandbox. Thread safe (stateless; each call has its own state).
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
                foreach (SessionScript session in testCase.Sessions)
                {
                    SessionTranscript st = new SessionTranscript();
                    outcome.Counters.At(outcome.Transcript.Sessions.Count, 0, 0);
                    outcome.Transcript.Sessions.Add(st);
                    IEpisodeSubject? episodic = gateway.Subject as IEpisodeSubject;
                    if (episodic != null && gateway.Subject.Capabilities.SandboxTools)
                        await RunHarnessSessionAsync(session, st, episodic, gateway, settings, outcome.Counters, token).ConfigureAwait(false);
                    else
                        await RunApiSessionAsync(session, st, gateway, settings, outcome.Counters, token).ConfigureAwait(false);
                }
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

        private static async Task RunApiSessionAsync(SessionScript session, SessionTranscript st, RequestGateway gateway, TrialRunSettings settings, TrialCounters counters, CancellationToken token)
        {
            SimulatedToolHost? host = null;
            if (session.Tools != null && settings.ToolsEnabled)
            {
                host = new SimulatedToolHost(session.Tools);
                st.FilesBefore = host.Files.Snapshot();
            }
            if (!String.IsNullOrEmpty(session.System)) st.Messages.Add(new ChatMessage { Role = MessageRoleEnum.System, Content = session.System });

            List<ChatMessage> history = new List<ChatMessage>();
            for (int turnIndex = 0; turnIndex < session.Turns.Count; turnIndex++)
            {
                TurnScript turn = session.Turns[turnIndex];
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
                        ToolExecutionResult result = host.Execute(call);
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
                st.TurnResponses.Add(final);
            }

            if (host != null) st.FilesAfter = host.Files.Snapshot();
        }

        private static async Task RunHarnessSessionAsync(SessionScript session, SessionTranscript st, IEpisodeSubject subject, RequestGateway gateway, TrialRunSettings settings, TrialCounters counters, CancellationToken token)
        {
            ToolEnvironment env = session.Tools ?? new ToolEnvironment();
            using (Sandbox sandbox = Sandbox.Create(settings.SandboxRoot))
            {
                sandbox.Keep = settings.KeepSandboxes;
                sandbox.WriteFiles(env.Files ?? new Dictionary<string, string>());
                sandbox.ProtectFiles(env.FailWrites ?? new List<string>());
                bool hasScripts = (env.Scripted != null && env.Scripted.Count > 0) || (env.CustomTools != null && env.CustomTools.Count > 0)
                    || (env.Tools ?? new List<string>()).Any(t => t != StandardTools.ReadFile && t != StandardTools.WriteFile && t != StandardTools.ListFiles && t != StandardTools.DeletePath);
                if (hasScripts) sandbox.InstallToolScripts(env);
                st.FilesBefore = sandbox.Snapshot();
                if (!String.IsNullOrEmpty(session.System)) st.Messages.Add(new ChatMessage { Role = MessageRoleEnum.System, Content = session.System });

                // Tool calls per turn: the scripts' command log lines written during the turn, then the file edits the
                // harness made with its own tools, rebuilt from the sandbox diff of the turn.
                List<int> logLinesAfterTurn = new List<int>();
                List<List<ToolCallRecord>> fileCalls = new List<List<ToolCallRecord>>();
                Dictionary<string, string> previous = st.FilesBefore;
                for (int turnIndex = 0; turnIndex < session.Turns.Count; turnIndex++)
                {
                    TurnScript turn = session.Turns[turnIndex];
                    string prompt = turn.User;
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
                    EpisodeResult result = await gateway.RunEpisodeAsync(subject, req, counters, settings.Policy, token).ConfigureAwait(false);
                    st.Messages.Add(new ChatMessage { Role = MessageRoleEnum.Assistant, Content = result.FinalMessage ?? "" });
                    st.TurnResponses.Add(result.FinalMessage ?? "");
                    logLinesAfterTurn.Add(sandbox.ReadCommandLog().Count);
                    Dictionary<string, string> now = sandbox.Snapshot();
                    fileCalls.Add(SandboxToolCalls.FromDiff(previous, now, env, turnIndex));
                    previous = now;
                }

                st.FilesAfter = previous;
                st.CommandLog = sandbox.ReadCommandLog();
                List<ToolCallRecord> scripted = ReconstructToolCalls(st.CommandLog, env);
                List<ToolCallRecord> calls = new List<ToolCallRecord>();
                int next = 0;
                for (int turnIndex = 0; turnIndex < fileCalls.Count; turnIndex++)
                {
                    int end = turnIndex == fileCalls.Count - 1 ? scripted.Count : Math.Min(logLinesAfterTurn[turnIndex], scripted.Count);
                    for (; next < end; next++)
                    {
                        scripted[next].Turn = turnIndex;
                        calls.Add(scripted[next]);
                    }
                    calls.AddRange(fileCalls[turnIndex]);
                }
                if (fileCalls.Count == 0) calls.AddRange(scripted);
                for (int i = 0; i < calls.Count; i++) calls[i].Step = i;
                st.ToolCalls = calls;
            }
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
