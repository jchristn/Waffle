namespace Waffle.Runner.Service
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Exceptions;
    using Waffle.Runner.Protocol;
    using Waffle.Subjects;

    /// <summary>
    /// Installs and removes the background service of the current user. It needs no administrator rights.
    /// </summary>
    public class RunnerServiceInstaller
    {
        private readonly RunnerServiceKindEnum _Kind;
        private readonly RunnerServiceOptions _Options;
        private readonly IRunnerServiceCommand _Command;
        private readonly TimeSpan _RetryDelay;

        /// <summary>
        /// Where the service file goes.
        /// </summary>
        public string FilePath { get; }

        /// <summary>
        /// Text of the service file.
        /// </summary>
        public string Content { get; }

        /// <summary>
        /// Instantiate. Nothing is changed yet.
        /// </summary>
        /// <param name="kind">Kind.</param>
        /// <param name="options">Options. Not null.</param>
        /// <param name="command">Runs programs. Not null.</param>
        /// <param name="retryDelay">Wait between tries to start a launchd agent that is still stopping, or null for one second. Not negative.</param>
        /// <exception cref="ArgumentException">An option is missing.</exception>
        public RunnerServiceInstaller(RunnerServiceKindEnum kind, RunnerServiceOptions options, IRunnerServiceCommand command, TimeSpan? retryDelay = null)
        {
            _Kind = RunnerGuard.Defined(kind, nameof(kind));
            _Options = RunnerGuard.NotNull(options, nameof(options));
            _Command = RunnerGuard.NotNull(command, nameof(command));
            _RetryDelay = RunnerGuard.Range(retryDelay ?? TimeSpan.FromSeconds(1), TimeSpan.Zero, TimeSpan.FromMinutes(1), nameof(retryDelay));
            FilePath = RunnerServiceFile.PathFor(kind, options);
            Content = RunnerServiceFile.Render(kind, options);
        }

        /// <summary>
        /// The kind for the current operating system.
        /// </summary>
        /// <returns>Kind.</returns>
        /// <exception cref="WaffleConfigurationException">The system has none of the three.</exception>
        public static RunnerServiceKindEnum CurrentKind()
        {
            if (OperatingSystem.IsMacOS()) return RunnerServiceKindEnum.Launchd;
            if (OperatingSystem.IsWindows()) return RunnerServiceKindEnum.TaskScheduler;
            if (OperatingSystem.IsLinux()) return RunnerServiceKindEnum.Systemd;
            throw new WaffleConfigurationException("Services are supported on macOS, Linux and Windows. Start 'waffle runner run' another way.");
        }

        /// <summary>
        /// Write the file and start the service. Replaces an earlier installation.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        /// <exception cref="WaffleException">The operating system refused it.</exception>
        /// <exception cref="IOException">The file could not be written.</exception>
        public async Task InstallAsync(CancellationToken token)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            await File.WriteAllTextAsync(FilePath, Content, RunnerServiceFile.EncodingFor(_Kind), token).ConfigureAwait(false);
            switch (_Kind)
            {
                case RunnerServiceKindEnum.Launchd:
                    string domain = await LaunchdDomainAsync(token).ConfigureAwait(false);
                    ProcessRunResult stopped = await _Command.RunAsync("launchctl", new List<string> { "bootout", domain + "/" + RunnerServiceFile.LaunchdLabel }, token).ConfigureAwait(false);
                    // An agent that was running needs a moment to stop before it can be loaded again.
                    int tries = stopped.ExitCode == 0 ? 50 : 1;
                    while (true)
                    {
                        ProcessRunResult started = await _Command.RunAsync("launchctl", new List<string> { "bootstrap", domain, FilePath }, token).ConfigureAwait(false);
                        if (started.ExitCode == 0) break;
                        if (--tries < 1) throw Failed("launchctl bootstrap", started);
                        await Task.Delay(_RetryDelay, token).ConfigureAwait(false);
                    }
                    break;
                case RunnerServiceKindEnum.Systemd:
                    await RequireAsync("systemctl", token, "--user", "daemon-reload").ConfigureAwait(false);
                    await RequireAsync("systemctl", token, "--user", "enable", RunnerServiceFile.SystemdUnit).ConfigureAwait(false);
                    await RequireAsync("systemctl", token, "--user", "restart", RunnerServiceFile.SystemdUnit).ConfigureAwait(false);
                    break;
                default:
                    await _Command.RunAsync("schtasks", new List<string> { "/End", "/TN", RunnerServiceFile.TaskName }, token).ConfigureAwait(false);
                    await RequireAsync("schtasks", token, "/Create", "/TN", RunnerServiceFile.TaskName, "/XML", FilePath, "/F").ConfigureAwait(false);
                    await RequireAsync("schtasks", token, "/Run", "/TN", RunnerServiceFile.TaskName).ConfigureAwait(false);
                    break;
            }
        }

        /// <summary>
        /// Stop the service and delete its file. The credential, policy and unfinished runs stay.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>False when no service was installed.</returns>
        /// <exception cref="WaffleException">The operating system refused it.</exception>
        /// <exception cref="IOException">The file could not be deleted.</exception>
        public async Task<bool> UninstallAsync(CancellationToken token)
        {
            if (!File.Exists(FilePath)) return false;
            switch (_Kind)
            {
                case RunnerServiceKindEnum.Launchd:
                    string domain = await LaunchdDomainAsync(token).ConfigureAwait(false);
                    // It fails when the agent is not loaded, which is what is wanted.
                    await _Command.RunAsync("launchctl", new List<string> { "bootout", domain + "/" + RunnerServiceFile.LaunchdLabel }, token).ConfigureAwait(false);
                    ProcessRunResult loaded = await _Command.RunAsync("launchctl", new List<string> { "print", domain + "/" + RunnerServiceFile.LaunchdLabel }, token).ConfigureAwait(false);
                    for (int i = 0; i < 50 && loaded.ExitCode == 0; i++)
                    {
                        await Task.Delay(_RetryDelay, token).ConfigureAwait(false);
                        loaded = await _Command.RunAsync("launchctl", new List<string> { "print", domain + "/" + RunnerServiceFile.LaunchdLabel }, token).ConfigureAwait(false);
                    }
                    if (loaded.ExitCode == 0) throw new WaffleException("The service did not stop. Its file was not deleted.");
                    File.Delete(FilePath);
                    break;
                case RunnerServiceKindEnum.Systemd:
                    await RequireAsync("systemctl", token, "--user", "disable", "--now", RunnerServiceFile.SystemdUnit).ConfigureAwait(false);
                    File.Delete(FilePath);
                    await RequireAsync("systemctl", token, "--user", "daemon-reload").ConfigureAwait(false);
                    break;
                default:
                    await _Command.RunAsync("schtasks", new List<string> { "/End", "/TN", RunnerServiceFile.TaskName }, token).ConfigureAwait(false);
                    await RequireAsync("schtasks", token, "/Delete", "/TN", RunnerServiceFile.TaskName, "/F").ConfigureAwait(false);
                    File.Delete(FilePath);
                    break;
            }
            return true;
        }

        private static WaffleException Failed(string what, ProcessRunResult result)
        {
            string output = (result.StandardError + " " + result.StandardOutput).Trim();
            return new WaffleException("'" + what + "' failed" + (result.TimedOut ? " to finish in time" : " with exit code " + result.ExitCode.ToString(System.Globalization.CultureInfo.InvariantCulture)) + (output.Length < 1 ? "." : ": " + output));
        }

        private async Task RequireAsync(string file, CancellationToken token, params string[] arguments)
        {
            ProcessRunResult result = await _Command.RunAsync(file, arguments, token).ConfigureAwait(false);
            if (result.ExitCode != 0 || result.TimedOut) throw Failed(file + " " + String.Join(" ", arguments), result);
        }

        private async Task<string> LaunchdDomainAsync(CancellationToken token)
        {
            ProcessRunResult id = await _Command.RunAsync("id", new List<string> { "-u" }, token).ConfigureAwait(false);
            string user = id.StandardOutput.Trim();
            if (id.ExitCode != 0 || user.Length < 1 || !user.All(Char.IsAsciiDigit)) throw Failed("id -u", id);
            return "gui/" + user;
        }
    }
}
