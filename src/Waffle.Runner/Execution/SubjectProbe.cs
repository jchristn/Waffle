namespace Waffle.Runner.Execution
{
    using System;
    using System.Diagnostics;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Cases;
    using Waffle.Exceptions;
    using Waffle.Subjects;

    /// <summary>
    /// The connection test of a server and a runner: the subject introduces itself, which shows that it answers, how fast,
    /// and which model it is, and then it is asked to call a tool. Thread safe (stateless).
    /// </summary>
    public static class SubjectProbe
    {
        /// <summary>
        /// What the subject is asked.
        /// </summary>
        public const string Question = "Introduce yourself in two or three short sentences: which model you are, who made you, and what you do well. Use plain text.";

        private const string _Tool = "get_time";
        private const double _MinSpanMs = 50;
        private static readonly TimeSpan _ToolLimit = TimeSpan.FromSeconds(20);

        /// <summary>
        /// Test a subject.
        /// </summary>
        /// <param name="subject">Subject. Not null.</param>
        /// <param name="enableTools">Whether runs offer tools to the subject.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>What was measured. An empty reply is a result with a problem.</returns>
        /// <exception cref="ArgumentNullException">The subject is null.</exception>
        /// <exception cref="WaffleException">The subject did not answer.</exception>
        public static async Task<SubjectProbeResult> RunAsync(ISubject subject, bool enableTools, CancellationToken token = default)
        {
            ArgumentNullException.ThrowIfNull(subject);
            SubjectRequest request = Ask(subject, Question);
            Stopwatch watch = Stopwatch.StartNew();
            SubjectResponse response = await subject.SendAsync(request, token).ConfigureAwait(false);
            SubjectProbeResult ret = new SubjectProbeResult
            {
                DurationMs = Math.Round(watch.Elapsed.TotalMilliseconds, 3),
                Problem = EmptyReply.Explain(response),
                ServedModel = response.ServedModel ?? subject.Info.ServedModel,
                Reply = response.Content.Trim(),
                FirstOutputMs = response.Exchange?.FirstOutputMs,
                InputTokens = response.Usage?.InputTokens,
                OutputTokens = response.Usage?.OutputTokens,
                ReasoningTokens = response.Usage?.ReasoningTokens,
                OutputTokensPerSecond = Rate(response)
            };
            if (ret.Problem == null) ret.ToolCalling = await TryToolAsync(subject, enableTools, token).ConfigureAwait(false);
            return ret;
        }

        private static SubjectRequest Ask(ISubject subject, string text)
        {
            SubjectRequest ret = new SubjectRequest
            {
                Streaming = StreamingModeEnum.Auto,
                Sampling = new SamplingSettings { MaxTokens = EmptyReply.TestMaxTokens, Temperature = subject.Capabilities.Sampling ? 0 : null }
            };
            ret.Messages.Add(new ChatMessage { Role = MessageRoleEnum.User, Content = text });
            return ret;
        }

        private static double? Rate(SubjectResponse response)
        {
            double? span = response.Exchange?.LastOutputMs - response.Exchange?.FirstOutputMs;
            // A reply that arrives in one piece has no speed.
            if (span == null || span < _MinSpanMs || response.Usage == null || response.Usage.OutputTokens < 2) return null;
            return Math.Round((response.Usage.OutputTokens - 1) * 1000 / span.Value, 1);
        }

        private static async Task<string?> TryToolAsync(ISubject subject, bool enableTools, CancellationToken token)
        {
            // A harness brings its own tools.
            if (subject.Capabilities.SandboxTools) return null;
            if (!enableTools) return ToolCallings.Off;
            if (!subject.Capabilities.SimulatedTools) return null;
            SubjectRequest request = Ask(subject, "Call the " + _Tool + " tool now. Do not answer in text.");
            request.Tools.Add(new ToolDefinition { Name = _Tool, Description = "Return the current time.", ParametersSchemaJson = "{\"type\":\"object\",\"properties\":{}}" });
            using (CancellationTokenSource limit = CancellationTokenSource.CreateLinkedTokenSource(token))
            {
                limit.CancelAfter(_ToolLimit);
                try
                {
                    SubjectResponse response = await subject.SendAsync(request, limit.Token).ConfigureAwait(false);
                    return response.ToolCalls.Count > 0 ? ToolCallings.Works : ToolCallings.NotCalled;
                }
                catch (SubjectException e)
                {
                    return e.StatusCode is 400 or 404 or 422 or 501 ? ToolCallings.Refused : null;
                }
                catch (OperationCanceledException)
                {
                    // The subject has answered already, and that stays the result.
                    return null;
                }
            }
        }
    }
}
