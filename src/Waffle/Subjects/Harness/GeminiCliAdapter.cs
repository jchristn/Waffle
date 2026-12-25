namespace Waffle.Subjects.Harness
{
    using System;
    using System.Collections.Generic;
    using System.Text.Json;
    using Waffle.Subjects;
    using Waffle.Subjects.Api;

    /// <summary>
    /// Adapter for Gemini CLI: prompt on stdin, JSON output, --yolo inside the sandbox, --skip-trust for the fresh
    /// sandbox, --resume latest to resume (sessions are grouped by working folder). The JSON output reports usage per
    /// model under stats.models.&lt;model&gt;.tokens. Checked against gemini 0.68.0 on 2026-12-13, through a local
    /// generateContent endpoint (GOOGLE_GEMINI_BASE_URL) backed by Ollama.
    /// </summary>
    public class GeminiCliAdapter : HarnessAdapterBase
    {
        /// <inheritdoc />
        public override string Name
        {
            get { return "gemini"; }
        }

        /// <inheritdoc />
        public override string DefaultExecutable
        {
            get { return "gemini"; }
        }

        /// <inheritdoc />
        public override string Description
        {
            get { return "Gemini CLI: prompt on stdin, JSON output with usage, --yolo inside the sandbox, --resume latest to resume."; }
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
            get { return "GEMINI_CLI_HOME"; }
        }

        /// <inheritdoc />
        public override List<string> BuildArguments(HarnessInvocation invocation)
        {
            ArgumentNullException.ThrowIfNull(invocation);
            List<string> args = new List<string>();
            args.Add("--yolo");
            args.Add("--skip-trust");
            args.Add("--output-format");
            args.Add("json");
            if (!String.IsNullOrEmpty(invocation.Model))
            {
                args.Add("-m");
                args.Add(invocation.Model);
            }
            if (invocation.Resume)
            {
                args.Add("--resume");
                args.Add("latest");
            }
            AddExtra(args, invocation);
            return args;
        }

        /// <summary>
        /// Read the JSON object: the final message from response (or error.message when a failed run has no response,
        /// so the failure is explained), usage summed over stats.models.*.tokens (prompt as
        /// input; candidates and thoughts as output), and the served model from the model that has the main role,
        /// else the first model. Output that is not that object is read like the other adapters.
        /// </summary>
        /// <param name="standardOutput">Stdout.</param>
        /// <param name="standardError">Stderr.</param>
        /// <returns>Parsed output.</returns>
        public override HarnessOutput ParseOutput(string standardOutput, string standardError)
        {
            ArgumentNullException.ThrowIfNull(standardOutput);
            ArgumentNullException.ThrowIfNull(standardError);
            HarnessOutput ret = ParseJsonObject(standardOutput ?? "", new string[] { "response", "result", "text", "message" });
            string trimmed = (standardOutput ?? "").Trim();
            int start = trimmed.IndexOf('{', StringComparison.Ordinal);
            if (start < 0) return ret;
            try
            {
                using (JsonDocument doc = JsonDocument.Parse(trimmed.Substring(start)))
                {
                    if (doc.RootElement.ValueKind != JsonValueKind.Object) return ret;
                    string? response = ApiJson.GetString(doc.RootElement, "response");
                    if (response != null) ret.FinalMessage = response.Trim();
                    string? error = ApiJson.GetString(ApiJson.Get(doc.RootElement, "error"), "message");
                    if (response == null && error != null) ret.FinalMessage = error.Trim();
                    JsonElement models = ApiJson.Get(ApiJson.Get(doc.RootElement, "stats"), "models");
                    if (models.ValueKind != JsonValueKind.Object) return ret;
                    long input = 0;
                    long output = 0;
                    string? first = null;
                    string? main = null;
                    foreach (JsonProperty model in models.EnumerateObject())
                    {
                        first = first ?? model.Name;
                        if (ApiJson.Get(ApiJson.Get(model.Value, "roles"), "main").ValueKind == JsonValueKind.Object) main = main ?? model.Name;
                        JsonElement tokens = ApiJson.Get(model.Value, "tokens");
                        if (tokens.ValueKind != JsonValueKind.Object) continue;
                        long prompt = ApiJson.GetLong(tokens, "prompt");
                        if (prompt == 0) prompt = ApiJson.GetLong(tokens, "input");
                        input = Guard.Add(input, Guard.AtLeastZero(prompt));
                        foreach (string count in new string[] { "candidates", "thoughts" }) output = Guard.Add(output, Guard.AtLeastZero(ApiJson.GetLong(tokens, count)));
                    }
                    if (input > 0 || output > 0) ret.Usage = new TokenUsage { InputTokens = input, OutputTokens = output };
                    ret.ServedModel = ret.ServedModel ?? main ?? first;
                }
            }
            catch (JsonException)
            {
                // Not one JSON object; keep what the generic reader found.
            }
            return ret;
        }
    }
}
