namespace Waffle.Subjects.Harness
{
    using System;
    using System.Collections.Generic;
    using System.Text.Json;
    using Waffle.Subjects;
    using Waffle.Subjects.Api;

    /// <summary>
    /// Adapter for Cursor Agent (cursor-agent -p): prompt on stdin, JSON output, --force inside the sandbox.
    /// Not yet checked: cursor-agent was not installed when the other adapters were checked (2026-12-13).
    /// It takes no tool server: on 2027-01-01 the documentation at https://cursor.com/docs/cli describes another program (grok), and of
    /// cursor-agent only the worker command, so there is no documented way to give it an MCP server and take its own tools away for a run.
    /// </summary>
    public class CursorAdapter : HarnessAdapterBase
    {
        /// <inheritdoc />
        public override string Name
        {
            get { return "cursor"; }
        }

        /// <inheritdoc />
        public override string DefaultExecutable
        {
            get { return "cursor-agent"; }
        }

        /// <inheritdoc />
        public override string Description
        {
            get { return "Cursor Agent (cursor-agent -p): prompt on stdin, JSON output, --force inside the sandbox."; }
        }

        /// <inheritdoc />
        public override bool SupportsResume
        {
            get { return false; }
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
            args.Add("-p");
            args.Add("--output-format");
            args.Add("json");
            args.Add("--force");
            if (!String.IsNullOrEmpty(invocation.Model))
            {
                args.Add("--model");
                args.Add(invocation.Model);
            }
            AddExtra(args, invocation);
            return args;
        }

    }
}
