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
    /// Adapter for OpenCode (opencode run): prompt on stdin, text output, --continue to resume.
    /// --standalone runs a private server for the episode. Without it, opencode run hands the prompt to a shared
    /// background service that it starts on first use and leaves running: tool calls then run with that service's
    /// environment (no .waffle/bin on PATH, the variables of whichever run started it) and the service outlives Waffle.
    /// --auto approves tool use. Checked against opencode v2.2.0 with a local Ollama provider on 2026-12-13.
    /// </summary>
    public class OpenCodeAdapter : HarnessAdapterBase
    {
        /// <inheritdoc />
        public override string Name
        {
            get { return "opencode"; }
        }

        /// <inheritdoc />
        public override string DefaultExecutable
        {
            get { return "opencode"; }
        }

        /// <inheritdoc />
        public override string Description
        {
            get { return "OpenCode (opencode run --standalone): prompt on stdin, text output, --auto inside the sandbox, --continue to resume."; }
        }

        /// <inheritdoc />
        public override bool SupportsResume
        {
            get { return true; }
        }

        /// <inheritdoc />
        public override bool ReportsUsage
        {
            get { return false; }
        }

        /// <inheritdoc />
        public override string? ConfigDirectoryVariable
        {
            get { return null; }
        }

        /// <inheritdoc />
        public override bool SupportsToolServer
        {
            get { return true; }
        }

        /// <summary>
        /// The server and the permissions go into the project configuration of the sandbox, in the format of OpenCode 2, which
        /// refers to the token by the name of its variable. Everything but the tools of the server is denied. From
        /// https://opencode.ai/docs/config, /mcp-servers and /permissions, read on 2027-01-01. Not tried with OpenCode.
        /// </summary>
        /// <param name="invocation">Invocation with a tool server. Not null.</param>
        /// <returns>Setup.</returns>
        public override HarnessToolSetup SetUpToolServer(HarnessInvocation invocation)
        {
            ToolServerEndpoint server = ToolServerOf(invocation);
            HarnessToolSetup ret = TokenInEnvironment(server);
            ret.Files[".opencode/opencode.json"] = new JsonObject
            {
                ["mcp"] = new JsonObject
                {
                    ["servers"] = new JsonObject
                    {
                        [ToolServerEndpoint.ServerName] = new JsonObject
                        {
                            ["type"] = "remote",
                            ["url"] = server.Url,
                            ["oauth"] = false,
                            ["headers"] = new JsonObject { ["Authorization"] = "Bearer {env:" + ToolServerEndpoint.TokenVariable + "}" },
                            // Otherwise the model has to write JavaScript that calls the tools.
                            ["codemode"] = false,
                            ["protocol"] = "legacy",
                            ["pool"] = false
                        }
                    }
                },
                // The last rule that matches counts.
                ["permissions"] = new JsonArray(
                    new JsonObject { ["action"] = "*", ["resource"] = "*", ["effect"] = "deny" },
                    new JsonObject { ["action"] = ToolServerEndpoint.ServerName + "_*", ["resource"] = "*", ["effect"] = "allow" }),
                ["tool_output"] = new JsonObject { ["max_lines"] = 100000, ["max_bytes"] = 4000000 }
            }.ToJsonString();
            return ret;
        }

        /// <inheritdoc />
        public override List<string> BuildArguments(HarnessInvocation invocation)
        {
            ArgumentNullException.ThrowIfNull(invocation);
            List<string> args = new List<string>();
            args.Add("run");
            args.Add("--standalone");
            args.Add("--auto");
            if (!String.IsNullOrEmpty(invocation.Model))
            {
                args.Add("--model");
                args.Add(invocation.Model);
            }
            if (invocation.Resume) args.Add("--continue");
            AddExtra(args, invocation);
            return args;
        }
    }
}
