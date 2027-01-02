namespace Waffle.Subjects.Command
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics;
    using System.Globalization;
    using System.IO;
    using System.Linq;
    using System.Text;
    using System.Text.Json;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Cases;
    using Waffle.Exceptions;
    using Waffle.Subjects;
    using Waffle.Telemetry;

    /// <summary>
    /// Subject that runs any executable once per turn: the prompt goes in through stdin, a file or an argument, the response is read from stdout.
    /// Arguments are passed literally through ProcessStartInfo.ArgumentList; no shell is involved. Single turn only.
    /// Thread safe: each call starts its own process.
    /// </summary>
    public class CommandSubject : ISubject, ISecretHolder
    {
        private readonly CommandSubjectOptions _Options;

        /// <inheritdoc />
        public SubjectInfo Info { get; }

        /// <inheritdoc />
        public SubjectCapabilities Capabilities { get; }

        IEnumerable<string> ISecretHolder.SecretValues
        {
            get { return _Options.Environment.Values.ToList(); }
        }

        /// <summary>
        /// Instantiate the subject.
        /// </summary>
        /// <param name="options">Options. Not null.</param>
        /// <exception cref="ArgumentNullException">Options is null.</exception>
        /// <exception cref="WaffleConfigurationException">Options are invalid.</exception>
        public CommandSubject(CommandSubjectOptions options)
        {
            ArgumentNullException.ThrowIfNull(options);
            if (String.IsNullOrWhiteSpace(options.Command)) throw new WaffleConfigurationException("A command subject needs a command.");
            if (options.TimeoutSeconds < 1 || options.TimeoutSeconds > 3600) throw new WaffleConfigurationException("TimeoutSeconds must be between 1 and 3600; got " + options.TimeoutSeconds + ".");
            if (options.OutputMode == CommandOutputModeEnum.Json && String.IsNullOrWhiteSpace(options.OutputPath))
                throw new WaffleConfigurationException("JSON command output needs an output path, for example choices.0.message.content.");
            _Options = options;
            Info = new SubjectInfo
            {
                Access = AccessKindEnum.Command,
                Model = String.IsNullOrEmpty(options.Model) ? Path.GetFileName(options.Command) : options.Model,
                Command = options.Command,
                Tools = "off",
                Auth = new AuthInfo { Mode = "none" }
            };
            Capabilities = new SubjectCapabilities { MultiTurn = false, GivenReplies = false, SimulatedTools = false, SandboxTools = false, TokenUsage = false, AttemptTimeout = true, SamplingSeed = false };
        }

        /// <summary>
        /// Run the command once with the last user message (the system prompt, when present, is prepended with a
        /// blank line).
        /// </summary>
        /// <param name="request">Request. Not null.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>The response.</returns>
        /// <exception cref="ArgumentNullException">Request is null.</exception>
        /// <exception cref="SubjectException">Start failure, non-zero exit (not transient), timeout (transient) or unreadable output.</exception>
        public async Task<SubjectResponse> SendAsync(SubjectRequest request, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(request);
            string prompt = BuildPrompt(request);

            ProcessStartInfo psi = new ProcessStartInfo();
            psi.FileName = _Options.Command;
            if (request.WorkingDirectory != null)
            {
                psi.WorkingDirectory = request.WorkingDirectory;
                psi.Environment["PWD"] = request.WorkingDirectory;
            }
            foreach (KeyValuePair<string, string> kv in _Options.Environment) psi.Environment[kv.Key] = kv.Value;

            string? promptFile = null;
            try
            {
                if (_Options.InputMode == CommandInputModeEnum.File)
                {
                    promptFile = Path.Combine(Path.GetTempPath(), "waffle-prompt-" + Guid.NewGuid().ToString("N") + ".txt");
                    await File.WriteAllTextAsync(promptFile, prompt, new UTF8Encoding(false), token).ConfigureAwait(false);
                }

                bool substitutedPrompt = false;
                bool substitutedFile = false;
                foreach (string arg in _Options.Arguments)
                {
                    string a = arg;
                    if (promptFile != null && a.Contains("{promptFile}", StringComparison.Ordinal))
                    {
                        a = a.Replace("{promptFile}", promptFile, StringComparison.Ordinal);
                        substitutedFile = true;
                    }
                    if (_Options.InputMode == CommandInputModeEnum.Arg && a.Contains("{prompt}", StringComparison.Ordinal))
                    {
                        a = a.Replace("{prompt}", prompt, StringComparison.Ordinal);
                        substitutedPrompt = true;
                    }
                    psi.ArgumentList.Add(a);
                }
                if (promptFile != null && !substitutedFile) psi.ArgumentList.Add(promptFile);
                if (_Options.InputMode == CommandInputModeEnum.Arg && !substitutedPrompt) psi.ArgumentList.Add(prompt);

                string? stdin = _Options.InputMode == CommandInputModeEnum.Stdin ? prompt : null;
                int timeout = request.AttemptTimeoutSeconds ?? _Options.TimeoutSeconds;
                ProcessRunResult result = await ProcessRunner.RunAsync(psi, stdin, timeout, token).ConfigureAwait(false);
                if (result.TimedOut)
                    throw new SubjectException("Command '" + _Options.Command + "' timed out after " + timeout + " seconds and was killed.", null, true) { Failure = SubjectFailureEnum.Timeout };
                if (result.ExitCode != 0)
                    throw new SubjectException("Command '" + _Options.Command + "' exited with code " + result.ExitCode + ": "
                        + ProcessRunner.Excerpt(SecretScrubber.Scrub(result.StandardError, _Options.Environment.Values), 300), result.ExitCode, false);

                SubjectResponse resp = new SubjectResponse();
                resp.Content = _Options.OutputMode == CommandOutputModeEnum.Json
                    ? ReadJsonPath(result.StandardOutput, _Options.OutputPath ?? "")
                    : result.StandardOutput.Trim();
                return resp;
            }
            finally
            {
                if (promptFile != null)
                {
                    try
                    {
                        File.Delete(promptFile);
                    }
                    catch (IOException)
                    {
                        // Best effort cleanup of the temporary prompt file.
                    }
                }
            }
        }

        /// <summary>
        /// Read a value from JSON by a dotted path; numeric segments index arrays. A string value is returned as is,
        /// any other value as raw JSON.
        /// </summary>
        /// <param name="json">JSON text.</param>
        /// <param name="path">Dotted path, for example choices.0.message.content. Empty returns the whole document.</param>
        /// <returns>The value.</returns>
        /// <exception cref="SubjectException">Not JSON, or the path does not exist.</exception>
        public static string ReadJsonPath(string json, string path)
        {
            ArgumentNullException.ThrowIfNull(path);
            try
            {
                using (JsonDocument doc = JsonText.Parse(json))
                {
                    JsonElement current = doc.RootElement;
                    foreach (string seg in path.Split('.', StringSplitOptions.RemoveEmptyEntries))
                    {
                        int index;
                        if (current.ValueKind == JsonValueKind.Array && Int32.TryParse(seg, NumberStyles.Integer, CultureInfo.InvariantCulture, out index))
                        {
                            if (index < 0 || index >= current.GetArrayLength()) throw new SubjectException("Command output has no element " + index + " at '" + path + "'.");
                            current = current[index];
                        }
                        else if (current.ValueKind == JsonValueKind.Object && current.TryGetProperty(seg, out JsonElement next))
                        {
                            current = next;
                        }
                        else
                        {
                            throw new SubjectException("Command output has no value at '" + path + "' (missing '" + seg + "').");
                        }
                    }
                    if (current.ValueKind == JsonValueKind.String) return current.GetString() ?? "";
                    return current.GetRawText();
                }
            }
            catch (JsonException ex)
            {
                throw new SubjectException("Command output is not valid JSON: " + ex.Message, ex);
            }
        }

        /// <inheritdoc />
        public void Dispose()
        {
            GC.SuppressFinalize(this);
        }

        private static string BuildPrompt(SubjectRequest request)
        {
            ChatMessage? last = request.Messages.LastOrDefault(m => m.Role == MessageRoleEnum.User);
            string user = last != null ? last.Content : "";
            if (!String.IsNullOrEmpty(request.System)) return request.System + "\n\n" + user;
            return user;
        }
    }
}
