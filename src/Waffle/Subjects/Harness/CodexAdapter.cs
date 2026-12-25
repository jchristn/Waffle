namespace Waffle.Subjects.Harness
{
    using System;
    using System.Collections.Generic;
    using System.Text.Json;
    using Waffle.Subjects;
    using Waffle.Subjects.Api;

    /// <summary>
    /// Adapter for Codex (codex exec): prompt on stdin through -, JSONL events, workspace-write sandbox with no approvals, exec resume --last to resume.
    /// Flags checked against the --help of the installed codex CLI on 2026-12-13 (--full-auto no longer exists; the sandbox
    /// mode is set through -c sandbox_mode, which exec resume also accepts).
    /// </summary>
    public class CodexAdapter : HarnessAdapterBase
    {
        /// <inheritdoc />
        public override string Name
        {
            get { return "codex"; }
        }

        /// <inheritdoc />
        public override string DefaultExecutable
        {
            get { return "codex"; }
        }

        /// <inheritdoc />
        public override string Description
        {
            get { return "Codex (codex exec): prompt on stdin through -, JSONL events, workspace-write sandbox with no approvals, exec resume --last to resume."; }
        }

        /// <inheritdoc />
        public override bool SupportsResume
        {
            get { return true; }
        }

        /// <inheritdoc />
        public override bool ReportsUsage
        {
            get { return true; }
        }

        /// <inheritdoc />
        public override string? ConfigDirectoryVariable
        {
            get { return "CODEX_HOME"; }
        }

        /// <inheritdoc />
        public override List<string> BuildArguments(HarnessInvocation invocation)
        {
            ArgumentNullException.ThrowIfNull(invocation);
            List<string> args = new List<string>();
            args.Add("exec");
            if (invocation.Resume)
            {
                args.Add("resume");
                args.Add("--last");
            }
            args.Add("--json");
            args.Add("--skip-git-repo-check");
            args.Add("-c");
            args.Add("sandbox_mode=\"workspace-write\"");
            if (!String.IsNullOrEmpty(invocation.Model))
            {
                args.Add("--model");
                args.Add(invocation.Model);
            }
            if (!String.IsNullOrEmpty(invocation.ReasoningEffort))
            {
                args.Add("-c");
                args.Add("model_reasoning_effort=" + invocation.ReasoningEffort);
            }
            args.Add("-");
            AddExtra(args, invocation);
            return args;
        }

        /// <summary>
        /// Read JSONL events: the last completed agent_message item is the final message; turn.completed carries usage.
        /// </summary>
        /// <param name="standardOutput">Stdout.</param>
        /// <param name="standardError">Stderr.</param>
        /// <returns>Parsed output.</returns>
        public override HarnessOutput ParseOutput(string standardOutput, string standardError)
        {
            ArgumentNullException.ThrowIfNull(standardOutput);
            ArgumentNullException.ThrowIfNull(standardError);
            HarnessOutput ret = new HarnessOutput();
            string? last = null;
            long input = 0;
            long output = 0;
            long? cached = null;
            long? reasoning = null;
            bool sawUsage = false;
            foreach (string raw in (standardOutput ?? "").Split((char)10))
            {
                string line = raw.Trim();
                if (!line.StartsWith("{", StringComparison.Ordinal)) continue;
                try
                {
                    using (JsonDocument doc = JsonDocument.Parse(line))
                    {
                        JsonElement root = doc.RootElement;
                        string? type = ApiJson.GetString(root, "type");
                        JsonElement item = ApiJson.Get(root, "item");
                        if (type == "item.completed" && ApiJson.GetString(item, "type") == "agent_message")
                            last = ApiJson.GetString(item, "text") ?? last;
                        if (type == "turn.completed")
                        {
                            TokenUsage? u = ReadUsage(root);
                            if (u != null)
                            {
                                input = Guard.Add(input, u.InputTokens);
                                output = Guard.Add(output, u.OutputTokens);
                                if (u.CachedInputTokens != null) cached = Guard.Add(cached ?? 0, u.CachedInputTokens.Value);
                                if (u.ReasoningTokens != null) reasoning = Guard.Add(reasoning ?? 0, u.ReasoningTokens.Value);
                                sawUsage = true;
                            }
                        }
                    }
                }
                catch (JsonException)
                {
                    // Not an event line.
                }
            }
            if (last == null) return ParseJsonObject(standardOutput ?? "", new string[] { "result", "text", "message" });
            ret.FinalMessage = last.Trim();
            if (sawUsage) ret.Usage = new TokenUsage { InputTokens = input, OutputTokens = output, CachedInputTokens = cached, ReasoningTokens = reasoning };
            return ret;
        }
    }
}
