namespace Waffle.Subjects.Harness
{
    using System;
    using System.Collections.Generic;
    using System.Text.Json;
    using System.Text.Json.Nodes;
    using Waffle.Subjects;
    using Waffle.Subjects.Api;
    using Waffle.Subjects.ToolServer;

    /// <summary>
    /// Adapter for Claude Code (claude -p): prompt on stdin, JSON output with usage, bypassPermissions inside the sandbox, --continue to resume.
    /// Flags checked against the --help of the installed claude CLI on 2026-12-13.
    /// </summary>
    public class ClaudeCodeAdapter : HarnessAdapterBase
    {
        /// <inheritdoc />
        public override string Name
        {
            get { return "claude-code"; }
        }

        /// <inheritdoc />
        public override string DefaultExecutable
        {
            get { return "claude"; }
        }

        /// <inheritdoc />
        public override string Description
        {
            get { return "Claude Code (claude -p): prompt on stdin, JSON output with usage, bypassPermissions inside the sandbox, --continue to resume."; }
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
            get { return "CLAUDE_CONFIG_DIR"; }
        }

        /// <inheritdoc />
        public override bool SupportsToolServer
        {
            get { return true; }
        }

        /// <summary>
        /// The server goes into a file for --mcp-config, which refers to the token by the name of its variable. --strict-mcp-config
        /// leaves out the user's own servers, and --tools with an empty list takes away every built-in tool. From
        /// https://code.claude.com/docs/en/cli-reference, /mcp and /env-vars, read on 2027-01-01. Not tried with Claude Code.
        /// </summary>
        /// <param name="invocation">Invocation with a tool server. Not null.</param>
        /// <returns>Setup.</returns>
        public override HarnessToolSetup SetUpToolServer(HarnessInvocation invocation)
        {
            ToolServerEndpoint server = ToolServerOf(invocation);
            HarnessToolSetup ret = TokenInEnvironment(server);
            string file = ".waffle/mcp.json";
            ret.Files[file] = new JsonObject
            {
                ["mcpServers"] = new JsonObject
                {
                    [ToolServerEndpoint.ServerName] = new JsonObject
                    {
                        ["type"] = "http",
                        ["url"] = server.Url,
                        ["headers"] = new JsonObject { ["Authorization"] = "Bearer ${" + ToolServerEndpoint.TokenVariable + "}" },
                        // Otherwise the model has to search for the tools first.
                        ["alwaysLoad"] = true
                    }
                }
            }.ToJsonString();
            // The server speaks the protocol with a handshake only, and the tools are never those of an earlier trial.
            ret.Environment["MCP_PROTOCOL_NEGOTIATION"] = "legacy";
            ret.Environment["MCP_DISCOVERY_CACHE"] = "0";
            ret.Environment["ENABLE_CLAUDEAI_MCP_SERVERS"] = "false";
            ret.Environment["MAX_MCP_OUTPUT_TOKENS"] = "200000";
            ret.Arguments.AddRange(new string[] { "--tools", "", "--mcp-config", InSandbox(invocation, file), "--strict-mcp-config" });
            return ret;
        }

        /// <inheritdoc />
        public override List<string> BuildArguments(HarnessInvocation invocation)
        {
            ArgumentNullException.ThrowIfNull(invocation);
            List<string> args = new List<string>();
            args.Add("-p");
            args.Add("--output-format");
            args.Add("json");
            args.Add("--permission-mode");
            args.Add("bypassPermissions");
            if (!String.IsNullOrEmpty(invocation.Model))
            {
                args.Add("--model");
                args.Add(invocation.Model);
            }
            if (invocation.Resume) args.Add("--continue");
            AddExtra(args, invocation);
            return args;
        }

        /// <summary>
        /// Read the result object: the final message from result and usage from usage. The JSON output has no top-level
        /// model, so the served model is the modelUsage entry with the most output tokens.
        /// </summary>
        /// <param name="standardOutput">Stdout.</param>
        /// <param name="standardError">Stderr.</param>
        /// <returns>Parsed output.</returns>
        public override HarnessOutput ParseOutput(string standardOutput, string standardError)
        {
            ArgumentNullException.ThrowIfNull(standardOutput);
            ArgumentNullException.ThrowIfNull(standardError);
            HarnessOutput ret = ParseJsonObject(standardOutput ?? "", new string[] { "result", "response", "text", "message" });
            if (ret.ServedModel != null) return ret;
            string[] lines = (standardOutput ?? "").Trim().Split((char)10);
            for (int i = lines.Length - 1; i >= 0; i--)
            {
                string line = lines[i].Trim();
                if (!line.StartsWith("{", StringComparison.Ordinal)) continue;
                try
                {
                    using (JsonDocument doc = JsonText.Parse(line))
                    {
                        JsonElement models = ApiJson.Get(doc.RootElement, "modelUsage");
                        if (models.ValueKind != JsonValueKind.Object) continue;
                        long best = -1;
                        foreach (JsonProperty model in models.EnumerateObject())
                        {
                            long output = ApiJson.GetLong(model.Value, "outputTokens");
                            if (output > best)
                            {
                                best = output;
                                ret.ServedModel = model.Name;
                            }
                        }
                        return ret;
                    }
                }
                catch (JsonException)
                {
                    // Not the result line.
                }
            }
            return ret;
        }
    }
}
