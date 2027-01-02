namespace Waffle.Subjects.Harness
{
    using System;
    using System.Collections.Generic;
    using System.Text.Json;
    using Waffle.Subjects;
    using Waffle.Subjects.Api;
    using Waffle.Subjects.ToolServer;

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
        public override bool SupportsToolServer
        {
            get { return true; }
        }

        /// <summary>
        /// The server and the switches are overrides of the configuration with -c, and the token stays in its variable. Codex has
        /// no switch for all of its tools: the shell, web search, apps, images and agents are turned off, and the sandbox is
        /// read-only for what remains (apply_patch and the plan). Servers in the user's own config.toml stay on. From
        /// https://learn.chatgpt.com/docs/extend/mcp and /docs/config-file/config-reference, read on 2027-01-01. Not tried with Codex.
        /// </summary>
        /// <param name="invocation">Invocation with a tool server. Not null.</param>
        /// <returns>Setup.</returns>
        public override HarnessToolSetup SetUpToolServer(HarnessInvocation invocation)
        {
            ToolServerEndpoint server = ToolServerOf(invocation);
            HarnessToolSetup ret = TokenInEnvironment(server);
            string prefix = "mcp_servers." + ToolServerEndpoint.ServerName + ".";
            string[] overrides = new string[]
            {
                prefix + "url=\"" + server.Url + "\"",
                prefix + "bearer_token_env_var=\"" + ToolServerEndpoint.TokenVariable + "\"",
                // Codex then fails instead of going on without the tools.
                prefix + "required=true",
                prefix + "default_tools_approval_mode=\"approve\"",
                prefix + "tool_input_schema_max_bytes=100000",
                "tool_output_token_limit=100000",
                "features.shell_tool=false",
                "features.view_image=false",
                "features.multi_agent=false",
                "features.apps=false",
                "web_search=\"disabled\""
            };
            foreach (string item in overrides)
            {
                ret.Arguments.Add("-c");
                ret.Arguments.Add(item);
            }
            return ret;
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
            args.Add(invocation.ToolServer == null ? "sandbox_mode=\"workspace-write\"" : "sandbox_mode=\"read-only\"");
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
                    using (JsonDocument doc = JsonText.Parse(line))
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
