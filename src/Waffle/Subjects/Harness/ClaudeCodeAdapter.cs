namespace Waffle.Subjects.Harness
{
    using System;
    using System.Collections.Generic;
    using System.Text.Json;
    using Waffle.Subjects;
    using Waffle.Subjects.Api;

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
                    using (JsonDocument doc = JsonDocument.Parse(line))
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
