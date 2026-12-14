namespace Waffle.Subjects.Harness
{
    using System;
    using System.Collections.Generic;
    using System.Text.Json;
    using Waffle.Subjects;
    using Waffle.Subjects.Api;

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
