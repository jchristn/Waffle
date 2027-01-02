namespace Waffle.Subjects.Harness
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics;
    using System.IO;
    using System.Linq;
    using System.Text;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Cases;
    using Waffle.Exceptions;
    using Waffle.Subjects;
    using Waffle.Telemetry;

    /// <summary>
    /// Subject that runs an agent harness CLI non-interactively, one episode per turn, in a sandbox folder.
    /// A harness result measures the model and the harness together. The prompt reaches the harness through stdin
    /// or a prompt file under .waffle, never through a shell-interpreted argument. The sandbox's .waffle/bin folder
    /// is prepended to PATH so the case's tool scripts can be run by name. Thread safe: each episode starts its own process.
    /// </summary>
    public class HarnessSubject : IEpisodeSubject, ISecretHolder
    {
        private readonly HarnessSubjectOptions _Options;
        private readonly IHarnessAdapter _Adapter;
        private readonly string _Executable;
        private int _PromptCounter = 0;

        /// <inheritdoc />
        public SubjectInfo Info { get; }

        /// <inheritdoc />
        public SubjectCapabilities Capabilities { get; }

        IEnumerable<string> ISecretHolder.SecretValues
        {
            get { return _Options.Environment.Values.ToList(); }
        }

        /// <summary>
        /// The adapter in use.
        /// </summary>
        public IHarnessAdapter Adapter
        {
            get { return _Adapter; }
        }

        /// <summary>
        /// Full path of the harness executable.
        /// </summary>
        public string Executable
        {
            get { return _Executable; }
        }

        /// <summary>
        /// Instantiate the subject.
        /// </summary>
        /// <param name="options">Options. Not null.</param>
        /// <exception cref="ArgumentNullException">Options is null.</exception>
        /// <exception cref="Waffle.Exceptions.WaffleConfigurationException">Unknown adapter or executable not found.</exception>
        public HarnessSubject(HarnessSubjectOptions options)
            : this(options, FindAdapter(options))
        {
        }

        /// <summary>
        /// Instantiate the subject with a custom adapter (options.Harness is ignored).
        /// </summary>
        /// <param name="options">Options. Not null.</param>
        /// <param name="adapter">Adapter. Not null.</param>
        /// <exception cref="ArgumentNullException">Options or adapter is null.</exception>
        /// <exception cref="Waffle.Exceptions.WaffleConfigurationException">Invalid options or executable not found.</exception>
        public HarnessSubject(HarnessSubjectOptions options, IHarnessAdapter adapter)
        {
            ArgumentNullException.ThrowIfNull(options);
            ArgumentNullException.ThrowIfNull(adapter);
            if (options.EpisodeTimeoutSeconds < 10 || options.EpisodeTimeoutSeconds > 86400)
                throw new WaffleConfigurationException("EpisodeTimeoutSeconds must be between 10 and 86400; got " + options.EpisodeTimeoutSeconds + ".");
            if (adapter.RequiresExecutablePath && String.IsNullOrWhiteSpace(options.ExecutablePath))
                throw new WaffleConfigurationException("Harness '" + adapter.Name + "' needs an explicit executable path.");

            string? exe;
            if (!String.IsNullOrWhiteSpace(options.ExecutablePath))
            {
                exe = File.Exists(options.ExecutablePath) ? Path.GetFullPath(options.ExecutablePath) : HarnessLocator.FindOnPath(options.ExecutablePath);
                if (exe == null) throw new WaffleConfigurationException("Harness executable '" + options.ExecutablePath + "' was not found.");
            }
            else
            {
                exe = HarnessLocator.FindOnPath(adapter.DefaultExecutable);
                if (exe == null) throw new WaffleConfigurationException("Harness executable '" + adapter.DefaultExecutable + "' for '" + adapter.Name + "' was not found on PATH. Install it or pass its path.");
            }

            _Options = options;
            _Adapter = adapter;
            _Executable = exe;
            Info = new SubjectInfo
            {
                Access = AccessKindEnum.Harness,
                Model = options.Model,
                Harness = adapter.Name,
                Tools = "sandbox",
                Auth = new AuthInfo { Mode = "none", Source = String.IsNullOrEmpty(options.ConfigDirectory) ? "harness" : "harness-config-dir" }
            };
            Capabilities = new SubjectCapabilities
            {
                AttemptTimeout = true,
                SamplingSeed = false,
                MultiTurn = adapter.SupportsResume,
                GivenReplies = false,
                SimulatedTools = false,
                SandboxTools = true,
                ToolServer = adapter.SupportsToolServer,
                TokenUsage = adapter.ReportsUsage
            };
        }

        private static IHarnessAdapter FindAdapter(HarnessSubjectOptions options)
        {
            ArgumentNullException.ThrowIfNull(options);
            IHarnessAdapter? adapter = HarnessAdapterRegistry.Find(options.Harness);
            if (adapter == null)
                throw new WaffleConfigurationException("Unknown harness '" + options.Harness + "'. Valid harnesses: " + String.Join(", ", HarnessAdapterRegistry.All.Select(a => a.Name)) + ".");
            return adapter;
        }

        /// <summary>
        /// Run the executable with --version and record the result in Info.HarnessVersion.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>The version text, or null when it could not be read.</returns>
        public async Task<string?> DetectVersionAsync(CancellationToken token)
        {
            try
            {
                ProcessStartInfo psi = NewStartInfo();
                psi.ArgumentList.Add("--version");
                ProcessRunResult r = await ProcessRunner.RunAsync(psi, null, 15, token).ConfigureAwait(false);
                if (r.TimedOut || r.ExitCode != 0) return null;
                string v = r.StandardOutput.Trim().Split('\n').FirstOrDefault()?.Trim() ?? "";
                if (v.Length == 0) return null;
                Info.HarnessVersion = v;
                return v;
            }
            catch (SubjectException)
            {
                return null;
            }
        }

        /// <summary>
        /// Run a single text turn: an episode in a fresh, empty sandbox (deleted afterwards).
        /// </summary>
        /// <param name="request">Request. Not null.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Response.</returns>
        /// <exception cref="ArgumentNullException">Request is null.</exception>
        /// <exception cref="SubjectException">The harness failed or timed out.</exception>
        public async Task<SubjectResponse> SendAsync(SubjectRequest request, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(request);
            ChatMessage? last = request.Messages.LastOrDefault(m => m.Role == MessageRoleEnum.User);
            using (Sandbox sandbox = Sandbox.Create(null))
            {
                EpisodeRequest ep = new EpisodeRequest
                {
                    Prompt = last != null ? last.Content : "",
                    System = request.System,
                    SandboxDirectory = sandbox.Directory,
                    Sampling = request.Sampling ?? new SamplingSettings(),
                    Context = request.Context
                };
                EpisodeResult result = await RunEpisodeAsync(ep, token).ConfigureAwait(false);
                return new SubjectResponse
                {
                    Content = result.FinalMessage,
                    Usage = result.Usage,
                    ServedModel = result.ServedModel
                };
            }
        }

        /// <inheritdoc />
        public async Task<EpisodeResult> RunEpisodeAsync(EpisodeRequest request, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(request);
            if (String.IsNullOrEmpty(request.SandboxDirectory) || !Directory.Exists(request.SandboxDirectory))
                throw new SubjectException("Sandbox folder '" + request.SandboxDirectory + "' does not exist.");
            if (request.Resume && !_Adapter.SupportsResume)
                throw new SubjectException("Harness '" + _Adapter.Name + "' cannot resume an episode.");

            // The system prompt goes before the first turn only; a resumed episode already has it in its history.
            string prompt = String.IsNullOrEmpty(request.System) || request.Resume ? request.Prompt : request.System + "\n\n" + request.Prompt;
            string? promptFile = null;
            if (!_Adapter.PromptViaStdin)
            {
                string dir = Path.Combine(request.SandboxDirectory, Sandbox.WaffleFolder);
                Directory.CreateDirectory(dir);
                int n = Interlocked.Increment(ref _PromptCounter);
                promptFile = Path.Combine(dir, "prompt-" + n.ToString(System.Globalization.CultureInfo.InvariantCulture) + ".md");
                await File.WriteAllTextAsync(promptFile, prompt, new UTF8Encoding(false), token).ConfigureAwait(false);
            }

            if (request.ToolServer != null && !_Adapter.SupportsToolServer)
                throw new SubjectException("Harness '" + _Adapter.Name + "' cannot take an MCP server for a single run.");

            HarnessInvocation inv = new HarnessInvocation
            {
                Model = _Options.Model,
                ReasoningEffort = request.Sampling?.ReasoningEffort,
                PromptFile = promptFile,
                Resume = request.Resume,
                SandboxDirectory = request.SandboxDirectory,
                ToolServer = request.ToolServer
            };
            List<string> secrets = _Options.Environment.Values.ToList();
            HarnessToolSetup? tools = null;
            if (request.ToolServer != null)
            {
                secrets.Add(request.ToolServer.Token);
                tools = _Adapter.SetUpToolServer(inv);
                WriteSetup(request.SandboxDirectory, tools);
                inv.ExtraArguments.AddRange(tools.Arguments);
            }
            inv.ExtraArguments.AddRange(_Options.ExtraArguments);

            ProcessStartInfo psi = NewStartInfo();
            foreach (string a in _Adapter.BuildArguments(inv)) psi.ArgumentList.Add(a);
            psi.WorkingDirectory = request.SandboxDirectory;
            // Some harnesses (OpenCode) take their project folder from PWD rather than the process working directory;
            // an inherited PWD would point them at the folder Waffle was started from.
            if (!_Options.InheritEnvironment)
            {
                Dictionary<string, string?> keep = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
                foreach (string name in MinimalEnvironment)
                    if (psi.Environment.ContainsKey(name)) keep[name] = psi.Environment[name];
                psi.Environment.Clear();
                foreach (KeyValuePair<string, string?> kv in keep) psi.Environment[kv.Key] = kv.Value;
            }
            psi.Environment["PWD"] = request.SandboxDirectory;
            foreach (KeyValuePair<string, string> kv in _Options.Environment) psi.Environment[kv.Key] = kv.Value;
            if (!String.IsNullOrEmpty(_Options.ConfigDirectory) && !String.IsNullOrEmpty(_Adapter.ConfigDirectoryVariable))
                psi.Environment[_Adapter.ConfigDirectoryVariable] = _Options.ConfigDirectory;
            if (tools != null)
            {
                foreach (KeyValuePair<string, string> kv in tools.Environment) psi.Environment[kv.Key] = kv.Value;
                BypassProxy(psi.Environment);
            }
            string bin = Path.Combine(request.SandboxDirectory, Sandbox.WaffleFolder, "bin");
            string? path = psi.Environment.ContainsKey("PATH") ? psi.Environment["PATH"] : Environment.GetEnvironmentVariable("PATH");
            psi.Environment["PATH"] = bin + Path.PathSeparator + (path ?? "");

            int timeout = request.AttemptTimeoutSeconds ?? _Options.EpisodeTimeoutSeconds;
            HarnessRecorder recorder = new HarnessRecorder(TelemetryScope.Current, secrets);
            ProcessRunResult result;
            try
            {
                result = await ProcessRunner.RunAsync(psi, _Adapter.PromptViaStdin ? prompt : null, timeout, recorder.Trace, token).ConfigureAwait(false);
            }
            finally
            {
                recorder.Started();
            }
            recorder.Ended(result);
            if (result.TimedOut)
                throw new SubjectException("Harness '" + _Adapter.Name + "' timed out after " + timeout + " seconds and was killed.", null, true) { Failure = SubjectFailureEnum.Timeout };
            if (result.ExitCode != 0)
                throw new SubjectException("Harness '" + _Adapter.Name + "' exited with code " + result.ExitCode + ": "
                    + ProcessRunner.Excerpt(SecretScrubber.Scrub(FailureDetail(result), secrets), 300),
                    result.ExitCode, false);

            HarnessOutput output = _Adapter.ParseOutput(result.StandardOutput, result.StandardError);
            HarnessEventReader.Complete(output, result.StandardOutput);
            return new EpisodeResult
            {
                FinalMessage = output.FinalMessage ?? "",
                SessionId = output.SessionId,
                Turns = output.Turns,
                ToolCalls = output.ToolCalls,
                CostUsd = output.CostUsd,
                Usage = output.Usage,
                ServedModel = output.ServedModel,
                ExitCode = result.ExitCode,
                StandardError = ProcessRunner.Excerpt(SecretScrubber.Scrub(result.StandardError, secrets), 2000)
            };
        }

        /// <inheritdoc />
        public void Dispose()
        {
            GC.SuppressFinalize(this);
        }

        // The files can hold the token, so nobody else on the computer may read them.
        private static void WriteSetup(string sandbox, HarnessToolSetup setup)
        {
            string root = Path.GetFullPath(sandbox).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            foreach (KeyValuePair<string, string> file in setup.Files)
            {
                string full = Path.GetFullPath(Path.Combine(root, file.Key));
                if (!full.StartsWith(root, StringComparison.Ordinal)) throw new SubjectException("The file '" + file.Key + "' of the tool setup is outside of the sandbox.");
                try
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(full)!);
                    FileStreamOptions options = new FileStreamOptions { Mode = FileMode.Create, Access = FileAccess.Write };
                    if (!OperatingSystem.IsWindows()) options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
                    using (StreamWriter writer = new StreamWriter(full, new UTF8Encoding(false), options)) writer.Write(file.Value);
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                    throw new SubjectException("Could not write '" + file.Key + "' for the harness: " + ex.Message, ex);
                }
            }
        }

        // A proxy in the environment would get the requests to this computer as well.
        private static void BypassProxy(IDictionary<string, string?> environment)
        {
            string[] names = new string[] { "HTTP_PROXY", "http_proxy", "HTTPS_PROXY", "https_proxy", "ALL_PROXY", "all_proxy" };
            if (!names.Any(n => environment.ContainsKey(n))) return;
            foreach (string name in new string[] { "NO_PROXY", "no_proxy" })
            {
                string? before = environment.TryGetValue(name, out string? value) ? value : null;
                environment[name] = String.IsNullOrWhiteSpace(before) ? "127.0.0.1" : before + ",127.0.0.1";
            }
        }

        /// <summary>
        /// The text that explains a failed episode. Harnesses such as Claude Code report the error as their final
        /// message on stdout and print unrelated warnings on stderr, so the parsed final message comes first, then
        /// stderr; raw stdout is the last resort.
        /// </summary>
        /// <param name="result">Process result.</param>
        /// <returns>Detail text.</returns>
        private string FailureDetail(ProcessRunResult result)
        {
            string stderr = (result.StandardError ?? "").Trim();
            string message = "";
            if (!String.IsNullOrWhiteSpace(result.StandardOutput))
            {
                try
                {
                    message = (_Adapter.ParseOutput(result.StandardOutput, result.StandardError ?? "").FinalMessage ?? "").Trim();
                }
                catch (Exception ex) when (ex is FormatException || ex is InvalidOperationException || ex is ArgumentException)
                {
                    message = "";
                }
            }
            if (message.Length > 0 && stderr.Length > 0 && !stderr.Contains(message, StringComparison.Ordinal)) return message + " (stderr: " + stderr + ")";
            if (message.Length > 0) return message;
            if (stderr.Length > 0) return stderr;
            return (result.StandardOutput ?? "").Trim();
        }

        /// <summary>
        /// Variables a harness keeps when InheritEnvironment is false.
        /// </summary>
        public static IReadOnlyList<string> MinimalEnvironment { get; } = new List<string>
        {
            "PATH", "HOME", "USER", "LOGNAME", "SHELL", "TMPDIR", "TMP", "TEMP", "LANG", "LC_ALL", "LC_CTYPE", "TERM",
            "SystemRoot", "SystemDrive", "windir", "ComSpec", "PATHEXT", "USERPROFILE", "USERNAME", "APPDATA", "LOCALAPPDATA",
            "ProgramData", "ProgramFiles", "ProgramFiles(x86)", "DOTNET_ROOT"
        };

        private ProcessStartInfo NewStartInfo()
        {
            ProcessStartInfo psi = new ProcessStartInfo();
            if (_Executable.EndsWith(".dll", StringComparison.OrdinalIgnoreCase))
            {
                psi.FileName = "dotnet";
                psi.ArgumentList.Add(_Executable);
            }
            else
            {
                psi.FileName = _Executable;
            }
            return psi;
        }
    }
}
