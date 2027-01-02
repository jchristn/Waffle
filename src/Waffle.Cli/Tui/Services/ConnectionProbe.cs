namespace Waffle.Cli.Tui.Services
{
    using System;
    using System.Diagnostics;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Cases;
    using Waffle.Exceptions;
    using Waffle.Subjects;

    /// <summary>
    /// Checks a subject the way "waffle check" does: one tiny request (latency, served model, reply), then, for
    /// subjects with native tool calling, one request offering a tool. Used by the wizard and the Models screen.
    /// </summary>
    public static class ConnectionProbe
    {
        private static TimeSpan _Timeout = TimeSpan.FromSeconds(60);

        // Reasoning models spend tokens before they answer, so a probe leaves room for that.
        private const int _ProbeMaxTokens = 2048;
        /// <summary>
        /// Most time one check may take. Default 60 seconds.
        /// Minimum 1 millisecond, maximum 1 hour.
        /// </summary>
        public static TimeSpan Timeout
        {
            get { return _Timeout; }
            set { _Timeout = CliGuard.Range(value, TimeSpan.FromMilliseconds(1), TimeSpan.FromHours(1)); }
        }

        /// <summary>
        /// Build the subject and check it. Never throws for subject or configuration problems; they are reported in
        /// the result.
        /// </summary>
        /// <param name="build">Builds a subject from a spec (TuiContext.BuildSubject). Not null.</param>
        /// <param name="spec">Subject. Not null.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>The result.</returns>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        public static async Task<ConnectionCheck> CheckAsync(Func<SubjectSpec, SubjectBuildResult> build, SubjectSpec spec, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(build);
            ArgumentNullException.ThrowIfNull(spec);
            ConnectionCheck result = new ConnectionCheck();
            using (CancellationTokenSource cts = CancellationTokenSource.CreateLinkedTokenSource(token))
            {
                cts.CancelAfter(Timeout);
                try
                {
                    SubjectBuildResult built = build(spec);
                    result.Warnings.AddRange(built.Warnings);
                    using (ISubject? subject = built.Subject)
                    {
                        if (subject == null) throw new WaffleConfigurationException("The subject could not be built.");
                        SubjectRequest request = new SubjectRequest();
                        request.Messages.Add(new ChatMessage { Role = MessageRoleEnum.User, Content = "Reply with the single word: ready" });
                        request.Sampling = new SamplingSettings { MaxTokens = _ProbeMaxTokens, Temperature = subject.Capabilities.Sampling ? 0 : null };
                        Stopwatch sw = Stopwatch.StartNew();
                        SubjectResponse response = await subject.SendAsync(request, cts.Token).ConfigureAwait(false);
                        sw.Stop();
                        result.Ok = true;
                        result.LatencyMs = sw.ElapsedMilliseconds;
                        result.ServedModel = response.ServedModel ?? subject.Info.ServedModel;
                        result.Reply = TuiText.Truncate(TuiText.Plain(response.Content ?? ""), 60);
                        result.Tools = await ProbeToolsAsync(subject, spec, cts.Token).ConfigureAwait(false);
                    }
                }
                catch (WaffleException ex)
                {
                    result.Ok = false;
                    result.Error = ex.Message;
                }
                catch (OperationCanceledException)
                {
                    result.Ok = false;
                    result.Error = token.IsCancellationRequested ? "canceled." : "no reply within " + ((int)Timeout.TotalSeconds).ToString(System.Globalization.CultureInfo.InvariantCulture) + " seconds.";
                }
                catch (InvalidOperationException ex)
                {
                    result.Ok = false;
                    result.Error = ex.Message;
                }
            }
            result.CheckedUtc = DateTime.UtcNow;
            return result;
        }

        private static async Task<string> ProbeToolsAsync(ISubject subject, SubjectSpec spec, CancellationToken token)
        {
            if (subject.Capabilities.ToolServer) return "sandbox tools, and simulated tools through MCP";
            if (subject.Capabilities.SandboxTools) return "sandbox tools (the harness brings its own)";
            if (!subject.Capabilities.SimulatedTools) return "none for this access kind";
            if (!spec.EnableTools) return "not offered (tools off)";
            SubjectRequest request = new SubjectRequest();
            request.Messages.Add(new ChatMessage { Role = MessageRoleEnum.User, Content = "Call the get_time tool now. Do not answer in text." });
            request.Tools.Add(new ToolDefinition { Name = "get_time", Description = "Return the current time.", ParametersSchemaJson = "{\"type\":\"object\",\"properties\":{}}" });
            request.Sampling = new SamplingSettings { MaxTokens = _ProbeMaxTokens, Temperature = subject.Capabilities.Sampling ? 0 : null };
            try
            {
                SubjectResponse response = await subject.SendAsync(request, token).ConfigureAwait(false);
                return response.ToolCalls.Count > 0 ? "native (called " + response.ToolCalls[0].Name + ")" : "offered, but the model did not call the tool";
            }
            catch (SubjectException ex)
            {
                return "rejected: " + TuiText.Truncate(ex.Message, 60);
            }
        }
    }
}
