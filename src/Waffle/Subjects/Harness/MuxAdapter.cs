namespace Waffle.Subjects.Harness
{
    using System;
    using System.Collections.Generic;
    using System.Text.Json;
    using Waffle.Subjects;
    using Waffle.Subjects.Api;

    /// <summary>
    /// Adapter for Mux (mux --print): prompt on stdin, JSON output with usage, --yolo auto-approves tool calls inside
    /// the sandbox. A print run is stateless unless it names a session, so every episode runs under
    /// --session-id waffle-&lt;sandbox folder&gt;: the first turn creates the session and later turns continue it. The
    /// plain --continue would fail on the second turn (nothing was persisted) and is not scoped to the working folder.
    /// Checked against mux v3.0.0 with a local Ollama endpoint on 2026-12-13.
    /// </summary>
    public class MuxAdapter : HarnessAdapterBase
    {
        /// <inheritdoc />
        public override string Name
        {
            get { return "mux"; }
        }

        /// <inheritdoc />
        public override string DefaultExecutable
        {
            get { return "mux"; }
        }

        /// <inheritdoc />
        public override string Description
        {
            get { return "Mux (mux --print): prompt on stdin, JSON output with usage, --yolo inside the sandbox, a per-sandbox --session-id to resume."; }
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
            get { return "MUX_CONFIG_DIR"; }
        }

        /// <inheritdoc />
        public override List<string> BuildArguments(HarnessInvocation invocation)
        {
            ArgumentNullException.ThrowIfNull(invocation);
            List<string> args = new List<string>();
            args.Add("--print");
            args.Add("--yolo");
            args.Add("--output-format");
            args.Add("json");
            if (!String.IsNullOrEmpty(invocation.Model))
            {
                args.Add("--model");
                args.Add(invocation.Model);
            }
            if (!String.IsNullOrEmpty(invocation.ReasoningEffort))
            {
                args.Add("--effort");
                args.Add(invocation.ReasoningEffort);
            }
            string session = SessionName(invocation);
            if (session.Length > 0)
            {
                args.Add("--session-id");
                args.Add(session);
            }
            else if (invocation.Resume)
            {
                args.Add("--continue");
            }
            AddExtra(args, invocation);
            return args;
        }
    }
}
