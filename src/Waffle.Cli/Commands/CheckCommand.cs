namespace Waffle.Cli.Commands
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics;
    using System.Globalization;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Cases;
    using Waffle.Cli.Arguments;
    using Waffle.Exceptions;
    using Waffle.Judging;
    using Waffle.Runner.Execution;
    using Waffle.Subjects;

    /// <summary>
    /// waffle check: connect to the subject (and judge) with one tiny request and report model, served model, tool
    /// support and latency.
    /// </summary>
    public class CheckCommand : ICliCommand
    {
        // Reasoning models spend tokens before they answer, so a probe leaves room for that.
        private const int _ProbeMaxTokens = 2048;
        /// <inheritdoc />
        public string Name
        {
            get { return "check"; }
        }

        /// <inheritdoc />
        public string Summary
        {
            get { return "Connect to the subject (and judge) with one tiny request; report model, served model, tool support and latency."; }
        }

        /// <inheritdoc />
        public string UsageLine
        {
            get { return "check --model <name> [subject options] [judge options]"; }
        }

        /// <inheritdoc />
        public int MaxPositionals
        {
            get { return 0; }
        }

        /// <inheritdoc />
        public List<OptionDefinition> Options()
        {
            return OptionTables.Check();
        }

        /// <inheritdoc />
        public async Task<int> ExecuteAsync(CliEnvironment env, ParsedArguments a, CancellationToken token)
        {
            CliGuard.NotNull(env, nameof(env));
            CliGuard.NotNull(a, nameof(a));
            SubjectSpec spec = SubjectResolver.ResolveSpec(env, a);
            if (String.Equals(spec.Access, "harness", StringComparison.Ordinal)
                && !await HarnessConfirmation.ConfirmAsync(env, a, spec.Harness, System.IO.Path.GetTempPath(), "run one short real agent episode", token).ConfigureAwait(false))
                return ExitCodes.Failure;
            bool ok = true;
            SubjectBuildResult built = SubjectResolver.Build(env, spec);
            using (ISubject subject = built.Subject!)
            {
                ok &= await ProbeAsync(env, "Subject", subject, spec.EnableTools, token).ConfigureAwait(false);
            }

            SubjectSpec? judgeSpec = RunOptionsMapper.ToJudgeSpec(a, env.GetEnvironmentVariable);
            if (judgeSpec != null)
            {
                SubjectBuildResult judgeBuilt = SubjectResolver.Build(env, judgeSpec);
                using (ISubject judgeSubject = judgeBuilt.Subject!)
                {
                    ok &= await ProbeAsync(env, "Judge", judgeSubject, false, token).ConfigureAwait(false);
                }
                string? subjectFamily = ModelFamily.Detect(spec.Model);
                string? judgeFamily = a.GetString("--judge-family") ?? ModelFamily.Detect(judgeSpec.Model);
                if (subjectFamily != null && judgeFamily != null && String.Equals(subjectFamily, judgeFamily, StringComparison.OrdinalIgnoreCase))
                    await env.Stdout.WriteLineAsync("Warning: the judge is from the same model family as the subject (" + judgeFamily + ").").ConfigureAwait(false);
            }
            await env.Stdout.FlushAsync(token).ConfigureAwait(false);
            return ok ? ExitCodes.Success : ExitCodes.Failure;
        }

        private static async Task<bool> ProbeAsync(CliEnvironment env, string label, ISubject subject, bool probeTools, CancellationToken token)
        {
            SubjectInfo info = subject.Info;
            await env.Stdout.WriteLineAsync(label + ": " + info.Access.ToString().ToLowerInvariant() + (info.Provider != null ? " " + info.Provider : "") + (info.Endpoint != null ? " " + info.Endpoint : "")).ConfigureAwait(false);
            await env.Stdout.WriteLineAsync("  Model:         " + info.Model).ConfigureAwait(false);
            SubjectRequest request = new SubjectRequest();
            request.Messages.Add(new ChatMessage { Role = MessageRoleEnum.User, Content = "Reply with the single word: ready" });
            request.Sampling = new SamplingSettings { MaxTokens = _ProbeMaxTokens, Temperature = subject.Capabilities.Sampling ? 0 : null };
            Stopwatch sw = Stopwatch.StartNew();
            try
            {
                SubjectResponse response = await subject.SendAsync(request, token).ConfigureAwait(false);
                sw.Stop();
                await env.Stdout.WriteLineAsync("  Served model:  " + (response.ServedModel ?? info.ServedModel ?? "not reported")).ConfigureAwait(false);
                await env.Stdout.WriteLineAsync("  Latency:       " + sw.ElapsedMilliseconds.ToString(CultureInfo.InvariantCulture) + " ms").ConfigureAwait(false);
                string? empty = EmptyReply.Explain(response);
                if (empty != null)
                {
                    await env.Stdout.FlushAsync(token).ConfigureAwait(false);
                    await env.Stderr.WriteLineAsync("  FAILED:        " + empty).ConfigureAwait(false);
                    return false;
                }
                await env.Stdout.WriteLineAsync("  Response:      " + Trim(response.Content)).ConfigureAwait(false);
                if (response.Usage != null)
                    await env.Stdout.WriteLineAsync("  Usage:         " + response.Usage.InputTokens.ToString(CultureInfo.InvariantCulture) + " in, " + response.Usage.OutputTokens.ToString(CultureInfo.InvariantCulture) + " out").ConfigureAwait(false);
            }
            catch (SubjectException e)
            {
                await env.Stdout.FlushAsync(token).ConfigureAwait(false);
                await env.Stderr.WriteLineAsync("  FAILED:        " + e.Message).ConfigureAwait(false);
                return false;
            }

            string tools;
            if (subject.Capabilities.ToolServer) tools = "not probed (the harness brings its own tools; cases with simulated tools reach it through an MCP server of Waffle)";
            else if (subject.Capabilities.SandboxTools) tools = "not probed (the harness brings its own tools; Waffle's tools run as sandbox scripts)";
            else if (!probeTools && info.Access == AccessKindEnum.Api) tools = "not offered (--tools off; tool cases are reported as not applicable)";
            else if (!subject.Capabilities.SimulatedTools) tools = "not supported by this access kind (tool cases are reported as not applicable)";
            else tools = "not probed";
            if (probeTools && subject.Capabilities.SimulatedTools)
            {
                SubjectRequest toolRequest = new SubjectRequest();
                toolRequest.Messages.Add(new ChatMessage { Role = MessageRoleEnum.User, Content = "Call the get_time tool now. Do not answer in text." });
                toolRequest.Tools.Add(new ToolDefinition { Name = "get_time", Description = "Return the current time.", ParametersSchemaJson = "{\"type\":\"object\",\"properties\":{}}" });
                toolRequest.Sampling = new SamplingSettings { MaxTokens = _ProbeMaxTokens, Temperature = subject.Capabilities.Sampling ? 0 : null };
                try
                {
                    SubjectResponse toolResponse = await subject.SendAsync(toolRequest, token).ConfigureAwait(false);
                    tools = toolResponse.ToolCalls.Count > 0 ? "native (called " + toolResponse.ToolCalls[0].Name + ")" : "offered, but the model did not call the tool";
                }
                catch (SubjectException e)
                {
                    // The model answered, so it can be evaluated.
                    tools = e.IsTransient ? "could not be checked: " + e.Message + Environment.NewLine
                        + "                 Note: the model answered without tools. Try again to learn whether it supports them."
                        : "not supported: " + e.Message + Environment.NewLine
                        + "                 Note: the request with tools was refused. In a run, cases that need tools are reported" + Environment.NewLine
                        + "                 as not applicable, and all others run. Pass --tools off to skip the attempt.";
                }
            }
            await env.Stdout.WriteLineAsync("  Tools:         " + tools).ConfigureAwait(false);
            return true;
        }

        private static string Trim(string s)
        {
            string one = (s ?? "").Replace("\r", " ").Replace("\n", " ").Trim();
            return one.Length > 80 ? one.Substring(0, 80) + "..." : one;
        }
    }
}
