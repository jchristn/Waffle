namespace Waffle.Subjects.Harness
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Text.Json;
    using Waffle.Subjects;
    using Waffle.Subjects.Api;
    using Waffle.Subjects.ToolServer;

    /// <summary>
    /// Shared parsing helpers for harness adapters. Stateless.
    /// </summary>
    public abstract class HarnessAdapterBase : IHarnessAdapter
    {
        /// <inheritdoc />
        public abstract string Name { get; }

        /// <inheritdoc />
        public abstract string DefaultExecutable { get; }

        /// <inheritdoc />
        public abstract string Description { get; }

        /// <inheritdoc />
        public virtual bool SupportsResume
        {
            get { return false; }
        }

        /// <inheritdoc />
        public virtual bool ReportsUsage
        {
            get { return false; }
        }

        /// <inheritdoc />
        public virtual bool PromptViaStdin
        {
            get { return true; }
        }

        /// <inheritdoc />
        public virtual bool RequiresExecutablePath
        {
            get { return false; }
        }

        /// <inheritdoc />
        public virtual string? ConfigDirectoryVariable
        {
            get { return null; }
        }

        /// <inheritdoc />
        public virtual bool SupportsToolServer
        {
            get { return false; }
        }

        /// <inheritdoc />
        public virtual HarnessToolSetup SetUpToolServer(HarnessInvocation invocation)
        {
            ArgumentNullException.ThrowIfNull(invocation);
            throw new NotSupportedException("Harness '" + Name + "' cannot take an MCP server for a single run.");
        }

        /// <inheritdoc />
        public abstract List<string> BuildArguments(HarnessInvocation invocation);

        /// <inheritdoc />
        public virtual HarnessOutput ParseOutput(string standardOutput, string standardError)
        {
            ArgumentNullException.ThrowIfNull(standardOutput);
            ArgumentNullException.ThrowIfNull(standardError);
            HarnessOutput output = ParseJsonObject(standardOutput, new string[] { "result", "response", "text", "message" });
            return output;
        }

        /// <summary>
        /// Parse stdout as one JSON object (or the last JSON object line) and read the first present text property,
        /// with usage from a usage or stats object. Falls back to the trimmed text.
        /// </summary>
        /// <param name="standardOutput">Stdout.</param>
        /// <param name="textProperties">Property names to try for the final message.</param>
        /// <returns>Parsed output.</returns>
        protected static HarnessOutput ParseJsonObject(string standardOutput, string[] textProperties)
        {
            HarnessOutput ret = new HarnessOutput();
            string trimmed = (standardOutput ?? "").Trim();
            List<string> candidates = new List<string> { trimmed };
            candidates.AddRange(trimmed.Split('\n').Select(l => l.Trim()).Where(l => l.StartsWith("{", StringComparison.Ordinal)).Reverse());
            foreach (string candidate in candidates)
            {
                if (!candidate.StartsWith("{", StringComparison.Ordinal)) continue;
                try
                {
                    using (JsonDocument doc = JsonText.Parse(candidate))
                    {
                        JsonElement root = doc.RootElement;
                        if (root.ValueKind != JsonValueKind.Object) continue;
                        string? text = null;
                        foreach (string prop in textProperties)
                        {
                            text = ApiJson.GetString(root, prop);
                            if (text != null) break;
                        }
                        if (text == null) continue;
                        ret.FinalMessage = text.Trim();
                        ret.Usage = ReadUsage(root);
                        ret.ServedModel = ApiJson.GetString(root, "model");
                        return ret;
                    }
                }
                catch (JsonException)
                {
                    // Not JSON; try the next candidate.
                }
            }
            ret.FinalMessage = trimmed;
            return ret;
        }

        /// <summary>
        /// Read usage from an object with a usage (input_tokens, output_tokens) or stats property, or null.
        /// </summary>
        /// <param name="root">Object.</param>
        /// <returns>Usage or null.</returns>
        protected static TokenUsage? ReadUsage(JsonElement root)
        {
            JsonElement usage = ApiJson.Get(root, "usage");
            if (usage.ValueKind != JsonValueKind.Object) usage = ApiJson.Get(root, "stats");
            if (usage.ValueKind != JsonValueKind.Object) return null;
            long input = ApiJson.GetLong(usage, "input_tokens") + ApiJson.GetLong(usage, "cache_read_input_tokens") + ApiJson.GetLong(usage, "cache_creation_input_tokens");
            if (input == 0) input = ApiJson.GetLong(usage, "inputTokens") + ApiJson.GetLong(usage, "prompt_tokens");
            long output = ApiJson.GetLong(usage, "output_tokens");
            if (output == 0) output = ApiJson.GetLong(usage, "outputTokens") + ApiJson.GetLong(usage, "completion_tokens");
            if (input == 0 && output == 0) return null;
            return new TokenUsage
            {
                InputTokens = input,
                OutputTokens = output,
                CachedInputTokens = Stated(usage, "cache_read_input_tokens", "cached_input_tokens"),
                CacheWriteTokens = Stated(usage, "cache_creation_input_tokens"),
                ReasoningTokens = Stated(usage, "reasoning_output_tokens", "reasoning_tokens")
            };
        }

        private static long? Stated(JsonElement usage, params string[] names)
        {
            foreach (string name in names)
                if (ApiJson.Get(usage, name).ValueKind == JsonValueKind.Number) return ApiJson.GetLong(usage, name);
            return null;
        }

        /// <summary>
        /// A session name unique to the invocation's sandbox, "waffle-" followed by the sandbox folder name, for
        /// harnesses whose resume is not scoped to the working folder. Empty when the invocation has no sandbox folder.
        /// </summary>
        /// <param name="invocation">Invocation. Not null.</param>
        /// <returns>Session name or empty.</returns>
        protected static string SessionName(HarnessInvocation invocation)
        {
            ArgumentNullException.ThrowIfNull(invocation);
            string dir = (invocation.SandboxDirectory ?? "").TrimEnd('/', '\\');
            if (dir.Length == 0) return "";
            string name = Path.GetFileName(dir);
            if (name.Length == 0) return "";
            if (name.StartsWith("waffle-", StringComparison.Ordinal)) return name;
            return "waffle-" + name;
        }

        /// <summary>
        /// The tool server of an invocation.
        /// </summary>
        /// <param name="invocation">Invocation. Not null.</param>
        /// <returns>Endpoint.</returns>
        /// <exception cref="ArgumentNullException">Invocation or its tool server is null.</exception>
        protected static ToolServerEndpoint ToolServerOf(HarnessInvocation invocation)
        {
            ArgumentNullException.ThrowIfNull(invocation);
            return invocation.ToolServer ?? throw new ArgumentNullException(nameof(invocation), "The invocation has no tool server.");
        }

        /// <summary>
        /// A setup that passes the token in the environment variable ToolServerEndpoint.TokenVariable.
        /// </summary>
        /// <param name="server">Endpoint. Not null.</param>
        /// <returns>Setup without files and arguments.</returns>
        protected static HarnessToolSetup TokenInEnvironment(ToolServerEndpoint server)
        {
            ArgumentNullException.ThrowIfNull(server);
            HarnessToolSetup ret = new HarnessToolSetup();
            ret.Environment[ToolServerEndpoint.TokenVariable] = server.Token;
            return ret;
        }

        /// <summary>
        /// Full path of a file in the sandbox of an invocation.
        /// </summary>
        /// <param name="invocation">Invocation. Not null.</param>
        /// <param name="relativePath">Path with forward slashes. Not null.</param>
        /// <returns>Full path.</returns>
        protected static string InSandbox(HarnessInvocation invocation, string relativePath)
        {
            ArgumentNullException.ThrowIfNull(invocation);
            ArgumentNullException.ThrowIfNull(relativePath);
            return Path.Combine(invocation.SandboxDirectory, relativePath.Replace('/', Path.DirectorySeparatorChar));
        }

        /// <summary>
        /// Append the extra arguments of an invocation.
        /// </summary>
        /// <param name="args">Arguments being built.</param>
        /// <param name="invocation">Invocation.</param>
        protected static void AddExtra(List<string> args, HarnessInvocation invocation)
        {
            if (invocation.ExtraArguments != null) args.AddRange(invocation.ExtraArguments);
        }
    }
}
