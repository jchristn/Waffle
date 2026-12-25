namespace Waffle.Subjects.Harness
{
    using System;
    using System.Collections.Generic;
    using System.Text;
    using System.Text.Json;
    using Waffle.Subjects;
    using Waffle.Subjects.Api;

    /// <summary>
    /// Adapter for Pi coding agent (pi -p --mode json): prompt on stdin, JSONL events with usage and the served model,
    /// --continue to resume (Pi groups sessions by working folder, so the sandbox scopes it).
    /// Checked against pi 1.4.0 with a local Ollama provider on 2026-12-13.
    /// </summary>
    public class PiAdapter : HarnessAdapterBase
    {
        /// <inheritdoc />
        public override string Name
        {
            get { return "pi"; }
        }

        /// <inheritdoc />
        public override string DefaultExecutable
        {
            get { return "pi"; }
        }

        /// <inheritdoc />
        public override string Description
        {
            get { return "Pi coding agent (pi -p --mode json): prompt on stdin, JSONL events with usage, --continue to resume."; }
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
            get { return "PI_CODING_AGENT_DIR"; }
        }

        /// <inheritdoc />
        public override List<string> BuildArguments(HarnessInvocation invocation)
        {
            ArgumentNullException.ThrowIfNull(invocation);
            List<string> args = new List<string>();
            args.Add("-p");
            args.Add("--mode");
            args.Add("json");
            if (!String.IsNullOrEmpty(invocation.Model))
            {
                args.Add("--model");
                args.Add(invocation.Model);
            }
            if (!String.IsNullOrEmpty(invocation.ReasoningEffort))
            {
                args.Add("--thinking");
                args.Add(invocation.ReasoningEffort);
            }
            if (invocation.Resume) args.Add("--continue");
            AddExtra(args, invocation);
            return args;
        }

        /// <summary>
        /// Read the JSONL event stream: the final message is the text of the last assistant message_end event that has
        /// text, usage is summed over every assistant message (input, cacheRead and cacheWrite count as input), and the
        /// served model is the model of the last assistant message. Output that is not an event stream is read as text.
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
            string? model = null;
            long input = 0;
            long output = 0;
            bool sawEvent = false;
            foreach (string raw in (standardOutput ?? "").Split((char)10))
            {
                string line = raw.Trim();
                if (!line.StartsWith("{", StringComparison.Ordinal)) continue;
                try
                {
                    using (JsonDocument doc = JsonDocument.Parse(line))
                    {
                        JsonElement root = doc.RootElement;
                        if (root.ValueKind != JsonValueKind.Object) continue;
                        if (ApiJson.GetString(root, "type") != "message_end") continue;
                        JsonElement message = ApiJson.Get(root, "message");
                        if (ApiJson.GetString(message, "role") != "assistant") continue;
                        sawEvent = true;
                        model = ApiJson.GetString(message, "model") ?? model;
                        JsonElement usage = ApiJson.Get(message, "usage");
                        if (usage.ValueKind == JsonValueKind.Object)
                        {
                            foreach (string count in new string[] { "input", "cacheRead", "cacheWrite" }) input = Guard.Add(input, Guard.AtLeastZero(ApiJson.GetLong(usage, count)));
                            output = Guard.Add(output, Guard.AtLeastZero(ApiJson.GetLong(usage, "output")));
                        }
                        string text = TextOf(ApiJson.Get(message, "content"));
                        if (text.Trim().Length > 0) last = text;
                    }
                }
                catch (JsonException)
                {
                    // Not an event line.
                }
            }
            if (!sawEvent) return ParseJsonObject(standardOutput ?? "", new string[] { "result", "text", "message" });
            ret.FinalMessage = (last ?? "").Trim();
            ret.ServedModel = model;
            if (input > 0 || output > 0) ret.Usage = new TokenUsage { InputTokens = input, OutputTokens = output };
            return ret;
        }

        private static string TextOf(JsonElement content)
        {
            if (content.ValueKind == JsonValueKind.String) return content.GetString() ?? "";
            if (content.ValueKind != JsonValueKind.Array) return "";
            StringBuilder sb = new StringBuilder();
            foreach (JsonElement block in content.EnumerateArray())
            {
                if (block.ValueKind != JsonValueKind.Object) continue;
                if (ApiJson.GetString(block, "type") != "text") continue;
                string? t = ApiJson.GetString(block, "text");
                if (String.IsNullOrEmpty(t)) continue;
                if (sb.Length > 0) sb.Append('\n');
                sb.Append(t);
            }
            return sb.ToString();
        }
    }
}
