namespace Waffle.Subjects.Harness
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.Json;
    using System.Text.Json.Nodes;
    using Waffle.Subjects;
    using Waffle.Subjects.ToolServer;

    /// <summary>
    /// Adapter for Test.FakeHarness, the console app that impersonates a harness in tests. Needs an explicit
    /// executable path. The prompt goes through stdin (fake) or a prompt file passed as --prompt-file (fake-file).
    /// Output: the final message on stdout, plus an optional line {"usage":{"input_tokens":n,"output_tokens":n}}.
    /// </summary>
    public class FakeHarnessAdapter : HarnessAdapterBase
    {
        private readonly bool _ViaFile;

        /// <summary>
        /// Instantiate the adapter.
        /// </summary>
        /// <param name="viaFile">True to pass the prompt through a file (adapter name fake-file).</param>
        public FakeHarnessAdapter(bool viaFile)
        {
            _ViaFile = viaFile;
        }

        /// <inheritdoc />
        public override string Name
        {
            get { return _ViaFile ? "fake-file" : "fake"; }
        }

        /// <inheritdoc />
        public override string DefaultExecutable
        {
            get { return "Test.FakeHarness"; }
        }

        /// <inheritdoc />
        public override string Description
        {
            get { return "Test double that impersonates a harness (tests only; needs --harness-path)."; }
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
        public override bool PromptViaStdin
        {
            get { return !_ViaFile; }
        }

        /// <inheritdoc />
        public override bool RequiresExecutablePath
        {
            get { return true; }
        }

        /// <inheritdoc />
        public override string? ConfigDirectoryVariable
        {
            get { return "FAKE_HARNESS_CONFIG_DIR"; }
        }

        /// <inheritdoc />
        public override bool SupportsToolServer
        {
            get { return true; }
        }

        /// <summary>
        /// The server goes into a file for --mcp-config, as with Claude Code.
        /// </summary>
        /// <param name="invocation">Invocation with a tool server. Not null.</param>
        /// <returns>Setup.</returns>
        public override HarnessToolSetup SetUpToolServer(HarnessInvocation invocation)
        {
            ToolServerEndpoint server = ToolServerOf(invocation);
            HarnessToolSetup ret = TokenInEnvironment(server);
            string file = ".waffle/mcp.json";
            ret.Files[file] = new JsonObject { ["url"] = server.Url, ["urlWithToken"] = server.UrlWithToken }.ToJsonString();
            ret.Arguments.AddRange(new string[] { "--mcp-config", InSandbox(invocation, file) });
            return ret;
        }

        /// <inheritdoc />
        public override List<string> BuildArguments(HarnessInvocation invocation)
        {
            ArgumentNullException.ThrowIfNull(invocation);
            List<string> args = new List<string>();
            if (!String.IsNullOrEmpty(invocation.PromptFile))
            {
                args.Add("--prompt-file");
                args.Add(invocation.PromptFile);
            }
            if (!String.IsNullOrEmpty(invocation.Model))
            {
                args.Add("--model");
                args.Add(invocation.Model);
            }
            if (invocation.Resume) args.Add("--resume");
            AddExtra(args, invocation);
            return args;
        }

        /// <inheritdoc />
        public override HarnessOutput ParseOutput(string standardOutput, string standardError)
        {
            ArgumentNullException.ThrowIfNull(standardOutput);
            ArgumentNullException.ThrowIfNull(standardError);
            HarnessOutput ret = new HarnessOutput();
            List<string> lines = new List<string>();
            foreach (string raw in (standardOutput ?? "").Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n'))
            {
                string trimmed = raw.Trim();
                if (trimmed.StartsWith("{\"usage\"", StringComparison.Ordinal))
                {
                    try
                    {
                        using (JsonDocument doc = JsonText.Parse(trimmed))
                        {
                            ret.Usage = ReadUsage(doc.RootElement);
                            continue;
                        }
                    }
                    catch (JsonException)
                    {
                        // Not a usage line; keep it as text.
                    }
                }
                lines.Add(raw);
            }
            ret.FinalMessage = String.Join("\n", lines).Trim();
            return ret;
        }
    }
}
